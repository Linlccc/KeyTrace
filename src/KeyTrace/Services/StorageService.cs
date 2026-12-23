using System.Globalization;
using System.Text;
using KeyTrace.Native;
using Microsoft.Data.Sqlite;

namespace KeyTrace.Services;

public interface IStatsSource
{
    event Action? DataChanged;

    /// <summary>查询指定时间范围的统计快照；<paramref name="idleGapMinutes"/> 为判定空闲的连续无操作分钟数。</summary>
    Task<StatsSnapshot> QueryAsync(RangeSelection range, int idleGapMinutes = 5, CancellationToken ct = default);

    /// <summary>分页查询输入事件明细。</summary>
    Task<EventPage> QueryEventsAsync(EventQuery query, CancellationToken ct = default);

    Task<StorageInfo> GetStorageInfoAsync(CancellationToken ct = default);

    Task ClearAllAsync(CancellationToken ct = default);
}

/// <summary>基于 SQLite 的输入记录存储与统计查询（原始事件 + 分钟级汇总表）。</summary>
public sealed class StorageService : IStatsSource
{
    const int SchemaVersion = 1;

    /// <summary>组合键修饰位：1=Ctrl，2=Alt，4=Shift，8=Meta。</summary>
    internal const int ModCtrl = 1, ModAlt = 2, ModShift = 4, ModMeta = 8;

    static readonly int s_maskCtrl = (int)(EventMask.LeftCtrl | EventMask.RightCtrl);
    static readonly int s_maskAlt = (int)(EventMask.LeftAlt | EventMask.RightAlt);
    static readonly int s_maskShift = (int)(EventMask.LeftShift | EventMask.RightShift);
    static readonly int s_maskMeta = (int)(EventMask.LeftMeta | EventMask.RightMeta);
    readonly string _dbPath;
    readonly string _connectionString;

    public StorageService(string dbPath)
    {
        _dbPath = dbPath;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            DefaultTimeout = 10,
            Pooling = true,
        }.ToString();
        using SqliteConnection conn = Open();
        InitializeSchema(conn);
    }

    public event Action? DataChanged;

    public string DatabasePath => _dbPath;

    SqliteConnection Open()
    {
        SqliteConnection conn = new(_connectionString);
        conn.Open();
        return conn;
    }

    void InitializeSchema(SqliteConnection conn)
    {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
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
            CREATE TABLE IF NOT EXISTS meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();

        string? version = null;
        using (SqliteCommand read = conn.CreateCommand())
        {
            read.CommandText = "SELECT value FROM meta WHERE key = 'rollup_version'";
            version = read.ExecuteScalar() as string;
        }
        if (version != SchemaVersion.ToString(CultureInfo.InvariantCulture))
        {
            BackfillRollups(conn);
            using SqliteCommand write = conn.CreateCommand();
            write.CommandText = "INSERT INTO meta (key, value) VALUES ('rollup_version', $v) ON CONFLICT(key) DO UPDATE SET value = excluded.value";
            write.Parameters.AddWithValue("$v", SchemaVersion.ToString(CultureInfo.InvariantCulture));
            write.ExecuteNonQuery();
        }
    }

    /// <summary>从原始事件表重建分钟级汇总表（旧版数据库升级或旧备份恢复后执行）。</summary>
    void BackfillRollups(SqliteConnection conn)
    {
        using SqliteTransaction tx = conn.BeginTransaction();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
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
                SELECT (time / 60000) * 60000 AS minute, key_code,
                    (CASE WHEN (mask & $ctrl) <> 0 THEN 1 ELSE 0 END) |
                    (CASE WHEN (mask & $alt) <> 0 THEN 2 ELSE 0 END) |
                    (CASE WHEN (mask & $shift) <> 0 THEN 4 ELSE 0 END) |
                    (CASE WHEN (mask & $meta) <> 0 THEN 8 ELSE 0 END) AS mods
                FROM key_events
                WHERE type = 0 AND key_code NOT IN ($ls, $rs, $lc, $rc, $la, $ra, $lm, $rm)
            ) WHERE mods <> 0
            GROUP BY minute, key_code, mods;
            """;
        cmd.Parameters.AddWithValue("$ctrl", s_maskCtrl);
        cmd.Parameters.AddWithValue("$alt", s_maskAlt);
        cmd.Parameters.AddWithValue("$shift", s_maskShift);
        cmd.Parameters.AddWithValue("$meta", s_maskMeta);
        cmd.Parameters.AddWithValue("$ls", (int)KeyCode.VcLeftShift);
        cmd.Parameters.AddWithValue("$rs", (int)KeyCode.VcRightShift);
        cmd.Parameters.AddWithValue("$lc", (int)KeyCode.VcLeftControl);
        cmd.Parameters.AddWithValue("$rc", (int)KeyCode.VcRightControl);
        cmd.Parameters.AddWithValue("$la", (int)KeyCode.VcLeftAlt);
        cmd.Parameters.AddWithValue("$ra", (int)KeyCode.VcRightAlt);
        cmd.Parameters.AddWithValue("$lm", (int)KeyCode.VcLeftMeta);
        cmd.Parameters.AddWithValue("$rm", (int)KeyCode.VcRightMeta);
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    internal static bool IsModifierKey(KeyCode key)
        => key is KeyCode.VcLeftShift or KeyCode.VcRightShift or KeyCode.VcLeftControl or KeyCode.VcRightControl
            or KeyCode.VcLeftAlt or KeyCode.VcRightAlt or KeyCode.VcLeftMeta or KeyCode.VcRightMeta;

    /// <summary>从事件掩码提取组合键修饰位（不含修饰键本身）。</summary>
    internal static int ComboMods(KeyCode key, int mask)
    {
        if (IsModifierKey(key)) return 0;
        int mods = 0;
        if ((mask & s_maskCtrl) != 0) mods |= ModCtrl;
        if ((mask & s_maskAlt) != 0) mods |= ModAlt;
        if ((mask & s_maskShift) != 0) mods |= ModShift;
        if ((mask & s_maskMeta) != 0) mods |= ModMeta;
        return mods;
    }

    #region 写入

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

    static long MinuteOf(long timeMs) => timeMs / 60000 * 60000;

    void SaveBatchCore(IReadOnlyList<KeyEventRecord> keys, IReadOnlyList<MouseEventRecord> mouse, IReadOnlyList<MovementBucket> movement)
    {
        using SqliteConnection conn = Open();
        using SqliteTransaction tx = conn.BeginTransaction();

        if (keys.Count > 0)
        {
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO key_events (time, type, key_code, mask) VALUES ($t, $ty, $k, $m)";
            SqliteParameter pt = cmd.Parameters.Add("$t", SqliteType.Integer);
            SqliteParameter pty = cmd.Parameters.Add("$ty", SqliteType.Integer);
            SqliteParameter pk = cmd.Parameters.Add("$k", SqliteType.Integer);
            SqliteParameter pm = cmd.Parameters.Add("$m", SqliteType.Integer);
            cmd.Prepare();
            foreach (KeyEventRecord r in keys)
            {
                pt.Value = r.TimeUtcMs;
                pty.Value = (int)r.Type;
                pk.Value = (int)r.KeyCode;
                pm.Value = r.Mask;
                cmd.ExecuteNonQuery();
            }
        }

        if (mouse.Count > 0)
        {
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO mouse_events (time, type, button, x, y, delta) VALUES ($t, $ty, $b, $x, $y, $d)";
            SqliteParameter pt = cmd.Parameters.Add("$t", SqliteType.Integer);
            SqliteParameter pty = cmd.Parameters.Add("$ty", SqliteType.Integer);
            SqliteParameter pb = cmd.Parameters.Add("$b", SqliteType.Integer);
            SqliteParameter px = cmd.Parameters.Add("$x", SqliteType.Integer);
            SqliteParameter py = cmd.Parameters.Add("$y", SqliteType.Integer);
            SqliteParameter pd = cmd.Parameters.Add("$d", SqliteType.Integer);
            cmd.Prepare();
            foreach (MouseEventRecord r in mouse)
            {
                pt.Value = r.TimeUtcMs;
                pty.Value = (int)r.Type;
                pb.Value = (int)r.Button;
                px.Value = r.X;
                py.Value = r.Y;
                pd.Value = r.Delta;
                cmd.ExecuteNonQuery();
            }
        }

        // 分钟级汇总
        Dictionary<long, MinuteAgg> minutes = [];
        Dictionary<(long Minute, int Key), long> keyMinutes = [];
        Dictionary<(long Minute, int Button), long> buttonMinutes = [];
        Dictionary<(long Minute, int Key, int Mods), long> combos = [];

        MinuteAgg Agg(long minute)
        {
            if (!minutes.TryGetValue(minute, out MinuteAgg? agg))
            {
                agg = new MinuteAgg();
                minutes[minute] = agg;
            }
            return agg;
        }

        foreach (KeyEventRecord r in keys)
        {
            if (r.Type != RecordType.Pressed) continue;
            long m = MinuteOf(r.TimeUtcMs);
            Agg(m).Keys++;
            (long, int) kk = (m, (int)r.KeyCode);
            keyMinutes[kk] = keyMinutes.GetValueOrDefault(kk) + 1;
            int mods = ComboMods(r.KeyCode, r.Mask);
            if (mods != 0)
            {
                (long, int, int) ck = (m, (int)r.KeyCode, mods);
                combos[ck] = combos.GetValueOrDefault(ck) + 1;
            }
        }

        foreach (MouseEventRecord r in mouse)
        {
            long m = MinuteOf(r.TimeUtcMs);
            if (r.Type == RecordType.Pressed)
            {
                Agg(m).Clicks++;
                (long, int) bk = (m, (int)r.Button);
                buttonMinutes[bk] = buttonMinutes.GetValueOrDefault(bk) + 1;
            }
            else if (r.Type == RecordType.Wheel)
            {
                MinuteAgg agg = Agg(m);
                if (r.Delta > 0) agg.WheelUp += r.Delta;
                else if (r.Delta < 0) agg.WheelDown -= r.Delta;
                agg.WheelEvents++;
            }
            else if (r.Type == RecordType.HorizontalWheel)
            {
                MinuteAgg agg = Agg(m);
                agg.WheelHSteps += Math.Abs(r.Delta);
                agg.WheelHEvents++;
            }
        }

        if (minutes.Count > 0)
        {
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO minute_stats (minute, keys, clicks, wheel_up, wheel_down, wheel_events, wheel_hsteps, wheel_hevents)
                VALUES ($m, $k, $c, $u, $d, $we, $whs, $whe)
                ON CONFLICT(minute) DO UPDATE SET
                    keys = keys + excluded.keys,
                    clicks = clicks + excluded.clicks,
                    wheel_up = wheel_up + excluded.wheel_up,
                    wheel_down = wheel_down + excluded.wheel_down,
                    wheel_events = wheel_events + excluded.wheel_events,
                    wheel_hsteps = wheel_hsteps + excluded.wheel_hsteps,
                    wheel_hevents = wheel_hevents + excluded.wheel_hevents
                """;
            SqliteParameter pm = cmd.Parameters.Add("$m", SqliteType.Integer);
            SqliteParameter pk = cmd.Parameters.Add("$k", SqliteType.Integer);
            SqliteParameter pc = cmd.Parameters.Add("$c", SqliteType.Integer);
            SqliteParameter pu = cmd.Parameters.Add("$u", SqliteType.Integer);
            SqliteParameter pd = cmd.Parameters.Add("$d", SqliteType.Integer);
            SqliteParameter pwe = cmd.Parameters.Add("$we", SqliteType.Integer);
            SqliteParameter pwhs = cmd.Parameters.Add("$whs", SqliteType.Integer);
            SqliteParameter pwhe = cmd.Parameters.Add("$whe", SqliteType.Integer);
            cmd.Prepare();
            foreach (KeyValuePair<long, MinuteAgg> kv in minutes)
            {
                pm.Value = kv.Key;
                pk.Value = kv.Value.Keys;
                pc.Value = kv.Value.Clicks;
                pu.Value = kv.Value.WheelUp;
                pd.Value = kv.Value.WheelDown;
                pwe.Value = kv.Value.WheelEvents;
                pwhs.Value = kv.Value.WheelHSteps;
                pwhe.Value = kv.Value.WheelHEvents;
                cmd.ExecuteNonQuery();
            }
        }

        if (movement.Count > 0)
        {
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO minute_stats (minute, distance, samples) VALUES ($m, $d, $s)
                ON CONFLICT(minute) DO UPDATE SET distance = distance + excluded.distance, samples = samples + excluded.samples
                """;
            SqliteParameter pm = cmd.Parameters.Add("$m", SqliteType.Integer);
            SqliteParameter pd = cmd.Parameters.Add("$d", SqliteType.Real);
            SqliteParameter ps = cmd.Parameters.Add("$s", SqliteType.Integer);
            cmd.Prepare();
            using SqliteCommand raw = conn.CreateCommand();
            raw.Transaction = tx;
            raw.CommandText = """
                INSERT INTO mouse_movement (minute, distance, samples) VALUES ($m, $d, $s)
                ON CONFLICT(minute) DO UPDATE SET distance = distance + excluded.distance, samples = samples + excluded.samples
                """;
            SqliteParameter rm = raw.Parameters.Add("$m", SqliteType.Integer);
            SqliteParameter rd = raw.Parameters.Add("$d", SqliteType.Real);
            SqliteParameter rs = raw.Parameters.Add("$s", SqliteType.Integer);
            raw.Prepare();
            foreach (MovementBucket b in movement)
            {
                long minute = MinuteOf(b.MinuteUtcMs);
                pm.Value = minute;
                pd.Value = b.DistancePx;
                ps.Value = b.Samples;
                cmd.ExecuteNonQuery();
                rm.Value = minute;
                rd.Value = b.DistancePx;
                rs.Value = b.Samples;
                raw.ExecuteNonQuery();
            }
        }

        if (keyMinutes.Count > 0)
        {
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO key_minute (minute, key_code, count) VALUES ($m, $k, $c)
                ON CONFLICT(minute, key_code) DO UPDATE SET count = count + excluded.count
                """;
            SqliteParameter pm = cmd.Parameters.Add("$m", SqliteType.Integer);
            SqliteParameter pk = cmd.Parameters.Add("$k", SqliteType.Integer);
            SqliteParameter pc = cmd.Parameters.Add("$c", SqliteType.Integer);
            cmd.Prepare();
            foreach (KeyValuePair<(long Minute, int Key), long> kv in keyMinutes)
            {
                pm.Value = kv.Key.Minute;
                pk.Value = kv.Key.Key;
                pc.Value = kv.Value;
                cmd.ExecuteNonQuery();
            }
        }

        if (buttonMinutes.Count > 0)
        {
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO button_minute (minute, button, count) VALUES ($m, $b, $c)
                ON CONFLICT(minute, button) DO UPDATE SET count = count + excluded.count
                """;
            SqliteParameter pm = cmd.Parameters.Add("$m", SqliteType.Integer);
            SqliteParameter pb = cmd.Parameters.Add("$b", SqliteType.Integer);
            SqliteParameter pc = cmd.Parameters.Add("$c", SqliteType.Integer);
            cmd.Prepare();
            foreach (KeyValuePair<(long Minute, int Button), long> kv in buttonMinutes)
            {
                pm.Value = kv.Key.Minute;
                pb.Value = kv.Key.Button;
                pc.Value = kv.Value;
                cmd.ExecuteNonQuery();
            }
        }

        if (combos.Count > 0)
        {
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO combo_minute (minute, key_code, mods, count) VALUES ($m, $k, $mods, $c)
                ON CONFLICT(minute, key_code, mods) DO UPDATE SET count = count + excluded.count
                """;
            SqliteParameter pm = cmd.Parameters.Add("$m", SqliteType.Integer);
            SqliteParameter pk = cmd.Parameters.Add("$k", SqliteType.Integer);
            SqliteParameter pmd = cmd.Parameters.Add("$mods", SqliteType.Integer);
            SqliteParameter pc = cmd.Parameters.Add("$c", SqliteType.Integer);
            cmd.Prepare();
            foreach (KeyValuePair<(long Minute, int Key, int Mods), long> kv in combos)
            {
                pm.Value = kv.Key.Minute;
                pk.Value = kv.Key.Key;
                pmd.Value = kv.Key.Mods;
                pc.Value = kv.Value;
                cmd.ExecuteNonQuery();
            }
        }

        tx.Commit();
    }

    static int ExecuteDelete(SqliteConnection conn, string table, string column, long cutoffUtcMs)
    {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = $"DELETE FROM {table} WHERE {column} < $c";
        cmd.Parameters.AddWithValue("$c", cutoffUtcMs);
        return cmd.ExecuteNonQuery();
    }

    /// <summary>删除早于指定时间（Unix 毫秒 UTC）的记录并回收空间，返回删除的行数。</summary>
    public Task<int> DeleteOlderThanAsync(long cutoffUtcMs, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            using SqliteConnection conn = Open();
            int removed = 0;
            removed += ExecuteDelete(conn, "key_events", "time", cutoffUtcMs);
            removed += ExecuteDelete(conn, "mouse_events", "time", cutoffUtcMs);
            removed += ExecuteDelete(conn, "mouse_movement", "minute", cutoffUtcMs);
            removed += ExecuteDelete(conn, "minute_stats", "minute", cutoffUtcMs);
            removed += ExecuteDelete(conn, "key_minute", "minute", cutoffUtcMs);
            removed += ExecuteDelete(conn, "button_minute", "minute", cutoffUtcMs);
            removed += ExecuteDelete(conn, "combo_minute", "minute", cutoffUtcMs);
            if (removed > 0)
            {
                using (SqliteCommand checkpoint = conn.CreateCommand())
                {
                    checkpoint.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                    checkpoint.ExecuteNonQuery();
                }
                using (SqliteCommand vacuum = conn.CreateCommand())
                {
                    vacuum.CommandText = "VACUUM;";
                    vacuum.ExecuteNonQuery();
                }
                DataChanged?.Invoke();
            }
            return removed;
        }, ct);
    }

    public Task ClearAllAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            using (SqliteConnection conn = Open())
            {
                using (SqliteCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandText = """
                        DELETE FROM key_events;
                        DELETE FROM mouse_events;
                        DELETE FROM mouse_movement;
                        DELETE FROM minute_stats;
                        DELETE FROM key_minute;
                        DELETE FROM button_minute;
                        DELETE FROM combo_minute;
                        PRAGMA wal_checkpoint(TRUNCATE);
                        VACUUM;
                        """;
                    cmd.ExecuteNonQuery();
                }
            }
            DataChanged?.Invoke();
        }, ct);
    }

    #endregion

    #region 备份与恢复

    /// <summary>把当前数据库完整备份到指定文件（SQLite 在线备份，输出单文件、无 WAL 附属文件）。</summary>
    public Task BackupToAsync(string destPath, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            string? dir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (File.Exists(destPath)) File.Delete(destPath);
            SqliteConnection.ClearAllPools();
            using SqliteConnection src = Open();
            using (SqliteCommand checkpoint = src.CreateCommand())
            {
                checkpoint.CommandText = "PRAGMA wal_checkpoint(FULL);";
                checkpoint.ExecuteNonQuery();
            }
            using SqliteConnection dst = new(new SqliteConnectionStringBuilder { DataSource = destPath, Pooling = false }.ToString());
            dst.Open();
            src.BackupDatabase(dst);
            using (SqliteCommand journal = dst.CreateCommand())
            {
                journal.CommandText = "PRAGMA journal_mode = DELETE;";
                journal.ExecuteNonQuery();
            }
        }, ct);
    }

    /// <summary>用备份文件整体替换当前数据库；旧格式备份会自动重建汇总表。</summary>
    public Task RestoreFromAsync(string sourcePath, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            if (!File.Exists(sourcePath)) throw new FileNotFoundException("找不到备份文件", sourcePath);
            string sourceConnection = new SqliteConnectionStringBuilder
            {
                DataSource = sourcePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            }.ToString();
            using (SqliteConnection probe = new(sourceConnection))
            {
                probe.Open();
                using SqliteCommand cmd = probe.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('key_events', 'mouse_events')";
                long tables = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (tables < 2) throw new InvalidDataException("备份文件格式不正确：缺少必要的数据表");
            }

            SqliteConnection.ClearAllPools();
            using (SqliteConnection src = new(sourceConnection))
            using (SqliteConnection dst = Open())
            {
                src.Open();
                src.BackupDatabase(dst);
            }
            SqliteConnection.ClearAllPools();
            using (SqliteConnection conn = Open())
                InitializeSchema(conn);
            DataChanged?.Invoke();
        }, ct);
    }

    #endregion

    #region 查询

    public Task<StatsSnapshot> QueryAsync(RangeSelection range, int idleGapMinutes = 5, CancellationToken ct = default)
        => Task.Run(() => QueryCore(range, idleGapMinutes), ct);

    readonly record struct RangeAggregate(
        long Keys, long Clicks, long WheelUp, long WheelDown, long WheelEvents,
        long WheelHSteps, long WheelHEvents, double Distance, long ActiveMinutes)
    {
        public PeriodTotals ToTotals() => new(Keys, Clicks, WheelUp + WheelDown, Distance, ActiveMinutes);
    }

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
        for (int i = 1; i < sortedActiveMinutes.Count; i++)
        {
            long cur = sortedActiveMinutes[i];
            if (cur - prev <= gapMs)
            {
                prev = cur;
            }
            else
            {
                total += (prev - sessionStart) / 60000 + 1;
                sessionStart = prev = cur;
            }
        }
        total += (prev - sessionStart) / 60000 + 1;
        return total;
    }

    static RangeAggregate ReadAggregate(SqliteConnection conn, long start, long end, int idleGapMinutes)
    {
        long keys = 0, clicks = 0, up = 0, down = 0, events = 0, hSteps = 0, hEvents = 0;
        double distance = 0;
        using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT COALESCE(SUM(keys), 0), COALESCE(SUM(clicks), 0),
                       COALESCE(SUM(wheel_up), 0), COALESCE(SUM(wheel_down), 0), COALESCE(SUM(wheel_events), 0),
                       COALESCE(SUM(wheel_hsteps), 0), COALESCE(SUM(wheel_hevents), 0), COALESCE(SUM(distance), 0)
                FROM minute_stats WHERE minute >= $s AND minute < $e
                """;
            cmd.Parameters.AddWithValue("$s", start);
            cmd.Parameters.AddWithValue("$e", end);
            using SqliteDataReader rd = cmd.ExecuteReader();
            if (rd.Read())
            {
                keys = rd.GetInt64(0);
                clicks = rd.GetInt64(1);
                up = rd.GetInt64(2);
                down = rd.GetInt64(3);
                events = rd.GetInt64(4);
                hSteps = rd.GetInt64(5);
                hEvents = rd.GetInt64(6);
                distance = rd.GetDouble(7);
            }
        }

        List<long> activeMinutes = [];
        using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT minute FROM minute_stats
                WHERE minute >= $s AND minute < $e
                  AND (keys > 0 OR clicks > 0 OR wheel_events > 0 OR wheel_hevents > 0 OR samples > 0 OR distance > 0)
                ORDER BY minute
                """;
            cmd.Parameters.AddWithValue("$s", start);
            cmd.Parameters.AddWithValue("$e", end);
            using SqliteDataReader rd = cmd.ExecuteReader();
            while (rd.Read()) activeMinutes.Add(rd.GetInt64(0));
        }
        long active = ComputeActiveMinutes(activeMinutes, idleGapMinutes);
        return new RangeAggregate(keys, clicks, up, down, events, hSteps, hEvents, distance, active);
    }

    static int QueryStreakDays(SqliteConnection conn, DateTime nowLocal)
    {
        HashSet<DateOnly> activeDays = [];
        using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT DISTINCT date(minute / 1000, 'unixepoch', 'localtime') AS d FROM minute_stats
                WHERE keys > 0 OR clicks > 0 OR wheel_events > 0 OR wheel_hevents > 0 OR samples > 0 OR distance > 0
                ORDER BY d DESC LIMIT 400
                """;
            using SqliteDataReader rd = cmd.ExecuteReader();
            while (rd.Read())
            {
                if (!rd.IsDBNull(0) && DateOnly.TryParseExact(rd.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
                    activeDays.Add(date);
            }
        }
        if (activeDays.Count == 0) return 0;
        DateOnly today = DateOnly.FromDateTime(nowLocal);
        DateOnly cursor;
        if (activeDays.Contains(today)) cursor = today;
        else if (activeDays.Contains(today.AddDays(-1))) cursor = today.AddDays(-1);
        else return 0;
        int streak = 0;
        while (activeDays.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }
        return streak;
    }

    private StatsSnapshot QueryCore(RangeSelection range, int idleGapMinutes)
    {
        int gap = Math.Clamp(idleGapMinutes, 1, 120);
        long start = TimeUtil.ToUnixMs(range.StartLocal);
        long end = TimeUtil.ToUnixMs(range.EndLocalExclusive);

        using SqliteConnection conn = Open();

        // 按键排行
        List<KeyCount> keys = [];
        using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT key_code, SUM(count) AS c FROM key_minute WHERE minute >= $s AND minute < $e GROUP BY key_code ORDER BY c DESC, key_code ASC";
            cmd.Parameters.AddWithValue("$s", start);
            cmd.Parameters.AddWithValue("$e", end);
            using SqliteDataReader rd = cmd.ExecuteReader();
            while (rd.Read()) keys.Add(new KeyCount((KeyCode)rd.GetInt32(0), rd.GetInt64(1)));
        }

        // 鼠标按键
        List<ButtonCount> buttons = [];
        using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT button, SUM(count) AS c FROM button_minute WHERE minute >= $s AND minute < $e GROUP BY button ORDER BY c DESC, button ASC";
            cmd.Parameters.AddWithValue("$s", start);
            cmd.Parameters.AddWithValue("$e", end);
            using SqliteDataReader rd = cmd.ExecuteReader();
            while (rd.Read()) buttons.Add(new ButtonCount((MouseButton)rd.GetInt32(0), rd.GetInt64(1)));
        }

        RangeAggregate agg = ReadAggregate(conn, start, end, gap);

        // 按小时聚合
        long[] keysByHour = new long[24];
        long[] clicksByHour = new long[24];
        using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT CAST(strftime('%H', minute / 1000, 'unixepoch', 'localtime') AS INTEGER) AS h,
                       SUM(keys), SUM(clicks)
                FROM minute_stats WHERE minute >= $s AND minute < $e GROUP BY h
                """;
            cmd.Parameters.AddWithValue("$s", start);
            cmd.Parameters.AddWithValue("$e", end);
            using SqliteDataReader rd = cmd.ExecuteReader();
            while (rd.Read())
            {
                int hour = rd.GetInt32(0);
                if (hour is >= 0 and < 24)
                {
                    keysByHour[hour] = rd.GetInt64(1);
                    clicksByHour[hour] = rd.GetInt64(2);
                }
            }
        }
        HourlyBucket[] hourly = new HourlyBucket[24];
        for (int h = 0; h < 24; h++) hourly[h] = new HourlyBucket(h, keysByHour[h], clicksByHour[h]);

        // 按天聚合
        Dictionary<DateOnly, DailyBucket> dailyMap = [];
        using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT date(minute / 1000, 'unixepoch', 'localtime') AS d,
                       SUM(keys), SUM(clicks), SUM(wheel_up), SUM(wheel_down), SUM(wheel_hsteps), SUM(distance)
                FROM minute_stats WHERE minute >= $s AND minute < $e GROUP BY d
                """;
            cmd.Parameters.AddWithValue("$s", start);
            cmd.Parameters.AddWithValue("$e", end);
            using SqliteDataReader rd = cmd.ExecuteReader();
            while (rd.Read())
            {
                if (!rd.IsDBNull(0) && DateOnly.TryParseExact(rd.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
                    dailyMap[date] = new DailyBucket(date, rd.GetInt64(1), rd.GetInt64(2), rd.GetInt64(3), rd.GetInt64(4), rd.GetInt64(5), rd.GetDouble(6));
            }
        }
        List<DailyBucket> daily = [];
        DateOnly firstDay = DateOnly.FromDateTime(range.StartLocal);
        int days = range.Days;
        for (int i = 0; i < days; i++)
        {
            DateOnly d = firstDay.AddDays(i);
            daily.Add(dailyMap.TryGetValue(d, out DailyBucket? bucket) ? bucket : new DailyBucket(d, 0, 0));
        }

        // 组合键排行
        List<ComboCount> combos = [];
        using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT key_code, mods, SUM(count) AS c FROM combo_minute
                WHERE minute >= $s AND minute < $e GROUP BY key_code, mods
                ORDER BY c DESC, key_code ASC, mods ASC LIMIT 8
                """;
            cmd.Parameters.AddWithValue("$s", start);
            cmd.Parameters.AddWithValue("$e", end);
            using SqliteDataReader rd = cmd.ExecuteReader();
            while (rd.Read()) combos.Add(new ComboCount((KeyCode)rd.GetInt32(0), rd.GetInt32(1), rd.GetInt64(2)));
        }

        // 最近一次事件时间
        long lastTime = 0;
        using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT MAX(t) FROM (
                    SELECT MAX(time) AS t FROM key_events WHERE time >= $s AND time < $e
                    UNION ALL
                    SELECT MAX(time) FROM mouse_events WHERE time >= $s AND time < $e
                )
                """;
            cmd.Parameters.AddWithValue("$s", start);
            cmd.Parameters.AddWithValue("$e", end);
            object? value = cmd.ExecuteScalar();
            if (value is long l) lastTime = l;
            else if (value is not null and not DBNull) lastTime = Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }
        DateTime? lastEvent = lastTime > 0 ? TimeUtil.FromUnixMs(lastTime) : null;

        // 上一周期对比
        long span = end - start;
        RangeAggregate prevAgg = ReadAggregate(conn, start - span, start, gap);
        string prevLabel = range.Kind switch
        {
            RangeKind.Today => "昨日",
            RangeKind.Yesterday => "前日",
            RangeKind.Last7Days => "前 7 天",
            RangeKind.Last30Days => "前 30 天",
            RangeKind.ThisMonth => $"前 {range.Days} 天",
            _ => range.IsSingleDay ? "前一日" : $"前 {range.Days} 天",
        };

        int streak = QueryStreakDays(conn, range.StartLocal);

        return new StatsSnapshot
        {
            StartLocal = range.StartLocal,
            EndLocalExclusive = range.EndLocalExclusive,
            Label = range.Label,
            KeyPresses = agg.Keys,
            Keys = keys,
            MouseClicks = agg.Clicks,
            Buttons = buttons,
            WheelUp = agg.WheelUp,
            WheelDown = agg.WheelDown,
            WheelEvents = agg.WheelEvents,
            WheelHorizontalSteps = agg.WheelHSteps,
            WheelHorizontalEvents = agg.WheelHEvents,
            MoveDistancePx = agg.Distance,
            ActiveMinutes = agg.ActiveMinutes,
            Hourly = hourly,
            Daily = daily,
            Combos = combos,
            LastEventLocal = lastEvent,
            Previous = prevAgg.ToTotals(),
            PreviousLabel = prevLabel,
            StreakDays = streak,
            IdleGapMinutes = gap,
        };
    }

    // ---------- 事件分页查询 ----------

    public Task<EventPage> QueryEventsAsync(EventQuery query, CancellationToken ct = default)
        => Task.Run(() => QueryEventsCore(query), ct);

    static (long Keys, long Mouse, long Wheel) ReadKindTotals(SqliteConnection conn, long start, long end)
    {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT COALESCE(SUM(keys), 0), COALESCE(SUM(clicks), 0), COALESCE(SUM(wheel_events + wheel_hevents), 0)
            FROM minute_stats WHERE minute >= $s AND minute < $e
            """;
        cmd.Parameters.AddWithValue("$s", start);
        cmd.Parameters.AddWithValue("$e", end);
        using SqliteDataReader rd = cmd.ExecuteReader();
        if (rd.Read()) return (rd.GetInt64(0), rd.GetInt64(1), rd.GetInt64(2));
        return (0, 0, 0);
    }

    static string IntList(IEnumerable<int> values) => string.Join(",", values.Select(v => v.ToString(CultureInfo.InvariantCulture)));

    EventPage QueryEventsCore(EventQuery q)
    {
        long start = TimeUtil.ToUnixMs(q.StartLocal);
        long end = TimeUtil.ToUnixMs(q.EndLocalExclusive);
        long anchorTime = q.NotAfterLocal is { } notAfter ? TimeUtil.ToUnixMs(notAfter) : long.MaxValue;
        int pageSize = Math.Clamp(q.PageSize, 1, 500);
        int pageIndex = Math.Max(0, q.PageIndex);

        using SqliteConnection conn = Open();
        (long keyTotal, long mouseTotal, long wheelTotal) = ReadKindTotals(conn, start, end);

        bool includeKeys = q.IncludeKeys && q.Kind is EventFilterKind.All or EventFilterKind.Key;
        bool includeButtons = q.IncludeButtons && q.Kind is EventFilterKind.All or EventFilterKind.Mouse;
        bool includeWheel = q.IncludeWheel && q.Kind is EventFilterKind.All or EventFilterKind.Wheel;

        if (includeKeys && q.KeyCodes is { Count: 0 }) includeKeys = false;
        if (includeButtons && q.Buttons is { Count: 0 }) includeButtons = false;

        List<string> parts = [];
        string range = "time >= $s AND time < $e AND time <= $anchor";
        if (includeKeys)
        {
            string keyFilter = q.KeyCodes is { } kc ? " AND key_code IN (" + IntList(kc.Select(k => (int)k)) + ")" : "";
            parts.Add("SELECT 0 AS src, id, time, type, key_code AS a, mask AS b, 0 AS x, 0 AS y FROM key_events WHERE " + range + keyFilter);
        }
        if (includeButtons || includeWheel)
        {
            List<string> mouseConds = [];
            if (includeButtons)
            {
                string buttonFilter = q.Buttons is { } bc ? " AND button IN (" + IntList(bc.Select(b => (int)b)) + ")" : "";
                mouseConds.Add("(type IN (0, 1)" + buttonFilter + ")");
            }
            if (includeWheel) mouseConds.Add("type IN (2, 3)");
            parts.Add("SELECT 1 AS src, id, time, type, button AS a, delta AS b, x, y FROM mouse_events WHERE " + range + " AND (" + string.Join(" OR ", mouseConds) + ")");
        }

        if (parts.Count == 0)
            return new EventPage([], 0, pageIndex, pageSize, keyTotal, mouseTotal, wheelTotal);

        string union = string.Join(" UNION ALL ", parts);
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Parameters.AddWithValue("$s", start);
        cmd.Parameters.AddWithValue("$e", end);
        cmd.Parameters.AddWithValue("$anchor", anchorTime);

        long total;
        using (SqliteCommand countCmd = conn.CreateCommand())
        {
            countCmd.CommandText = "SELECT COUNT(*) FROM (" + union + ")";
            foreach (SqliteParameter p in cmd.Parameters) countCmd.Parameters.AddWithValue(p.ParameterName, p.Value);
            total = Convert.ToInt64(countCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        int pageCount = Math.Max(1, (int)Math.Ceiling((double)total / pageSize));
        if (pageIndex >= pageCount) pageIndex = pageCount - 1;
        if (pageIndex < 0) pageIndex = 0;

        cmd.CommandText = "SELECT src, type, a, b, x, y, time FROM (" + union + ") ORDER BY time DESC, src ASC, id DESC LIMIT $limit OFFSET $offset";
        cmd.Parameters.AddWithValue("$limit", pageSize);
        cmd.Parameters.AddWithValue("$offset", pageIndex * pageSize);

        List<InputEventItem> items = [];
        using (SqliteDataReader rd = cmd.ExecuteReader())
        {
            while (rd.Read())
            {
                int src = rd.GetInt32(0);
                RecordType type = (RecordType)rd.GetInt32(1);
                int a = rd.GetInt32(2);
                int b = rd.GetInt32(3);
                int x = rd.GetInt32(4);
                int y = rd.GetInt32(5);
                DateTime local = TimeUtil.FromUnixMs(rd.GetInt64(6));
                if (src == 0)
                {
                    KeyCode code = (KeyCode)a;
                    items.Add(new InputEventItem(local, InputEventKind.Key, KeyCatalog.GetKeyName(code), FormatKeyDetail(type, code, (EventMask)b)));
                }
                else
                {
                    items.Add(CreateMouseEventItem(local, type, (MouseButton)a, x, y, b));
                }
            }
        }
        return new EventPage(items, (int)Math.Min(total, int.MaxValue), pageIndex, pageSize, keyTotal, mouseTotal, wheelTotal);
    }

    internal static InputEventItem CreateMouseEventItem(DateTime local, RecordType type, MouseButton button, int x, int y, int delta)
    {
        if (type == RecordType.Wheel)
        {
            string dir = delta >= 0 ? "向上" : "向下";
            return new InputEventItem(local, InputEventKind.Wheel, "滚轮", $"{dir}滚动 {Math.Abs(delta)} 格 · ({x}, {y})");
        }
        if (type == RecordType.HorizontalWheel)
        {
            string dir = delta >= 0 ? "向右" : "向左";
            return new InputEventItem(local, InputEventKind.Wheel, "横向滚轮", $"{dir}滚动 {Math.Abs(delta)} 格 · ({x}, {y})");
        }
        string action = type == RecordType.Pressed ? "按下" : "释放";
        return new InputEventItem(local, InputEventKind.Mouse, MouseButtonTitle(button), $"{action} · ({x}, {y})");
    }

    public Task<StorageInfo> GetStorageInfoAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            long bytes = FileLength(_dbPath) + FileLength(_dbPath + "-wal") + FileLength(_dbPath + "-shm");
            using SqliteConnection conn = Open();
            long keyEvents = ScalarLong(conn, "SELECT COUNT(*) FROM key_events");
            long mouseEvents = ScalarLong(conn, "SELECT COUNT(*) FROM mouse_events");
            long minKey = ScalarLong(conn, "SELECT COALESCE(MIN(time), 0) FROM key_events");
            long minMouse = ScalarLong(conn, "SELECT COALESCE(MIN(time), 0) FROM mouse_events");
            long min = minKey == 0 ? minMouse : minMouse == 0 ? minKey : Math.Min(minKey, minMouse);
            DateTime? oldest = min > 0 ? TimeUtil.FromUnixMs(min) : null;
            return new StorageInfo(bytes, keyEvents, mouseEvents, oldest);
        }, ct);
    }

    static long FileLength(string path)
    {
        try
        {
            FileInfo info = new(path);
            return info.Exists ? info.Length : 0;
        }
        catch
        {
            return 0;
        }
    }

    static string MouseButtonTitle(MouseButton button) => button switch
    {
        MouseButton.Button1 => "鼠标左键",
        MouseButton.Button2 => "鼠标右键",
        MouseButton.Button3 => "鼠标中键",
        MouseButton.Button4 => "鼠标侧键 1",
        MouseButton.Button5 => "鼠标侧键 2",
        _ => "鼠标",
    };

    internal static string FormatKeyDetail(RecordType type, KeyCode code, EventMask mask)
    {
        string state = type == RecordType.Pressed ? "按下" : "释放";
        if (type != RecordType.Pressed) return state;
        if (IsModifierKey(code)) return state;

        StringBuilder modifiers = new();
        if ((mask & (EventMask.LeftCtrl | EventMask.RightCtrl)) != 0) modifiers.Append("Ctrl + ");
        if ((mask & (EventMask.LeftAlt | EventMask.RightAlt)) != 0) modifiers.Append(Hotkeys.AltModifierLabel + " + ");
        if ((mask & (EventMask.LeftShift | EventMask.RightShift)) != 0) modifiers.Append("Shift + ");
        if ((mask & (EventMask.LeftMeta | EventMask.RightMeta)) != 0) modifiers.Append(Hotkeys.MetaModifierLabel + " + ");
        return modifiers.Length == 0 ? state : $"{state} · {modifiers.ToString().TrimEnd(' ', '+')}";
    }

    static long ScalarLong(SqliteConnection conn, string sql)
    {
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        object? value = cmd.ExecuteScalar();
        return value is null or DBNull ? 0 : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    #endregion
}
