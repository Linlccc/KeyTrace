using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using KeyTraceNext.Models;
using KeyTraceNext.Services;
using Microsoft.Data.Sqlite;
using SharpHook.Data;
using Xunit;

namespace KeyTraceNext.Tests;

public sealed class ExportServiceTests : IDisposable
{
    readonly string _dir;
    readonly string _dbPath;
    readonly DateTime _day = DateTime.Today;

    public ExportServiceTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "KeyTraceNextTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _dbPath = Path.Combine(_dir, "stats.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    static readonly DateTime ExportTime = new(2026, 1, 3, 8, 30, 0);

    static StatsSnapshot BuildSnapshot(bool withPrevious = true)
    {
        List<HourlyBucket> hours = [.. StatsSnapshot.CreateEmptyHours()];
        hours[10] = new HourlyBucket(10, 4, 2);
        return new StatsSnapshot
        {
            StartLocal = new DateTime(2026, 1, 1),
            EndLocalExclusive = new DateTime(2026, 1, 3),
            Label = "自定义, \"测试\"",
            KeyPresses = 4,
            Keys = [new KeyCount(KeyCode.VcA, 3), new KeyCount(KeyCode.VcSpace, 1)],
            MouseClicks = 2,
            Buttons = [new ButtonCount(MouseButton.Button1, 2)],
            WheelUp = 5,
            WheelDown = 3,
            WheelEvents = 2,
            WheelHorizontalSteps = 1,
            WheelHorizontalEvents = 1,
            MoveDistancePx = 1234.5,
            ActiveMinutes = 30,
            Hourly = hours,
            Daily =
            [
                new DailyBucket(new DateOnly(2026, 1, 1), 4, 2, 5, 3, 1, 1234.5),
                new DailyBucket(new DateOnly(2026, 1, 2), 0, 0),
            ],
            Combos = [new ComboCount(KeyCode.VcA, 1, 2)],
            LastEventLocal = new DateTime(2026, 1, 1, 12, 0, 0),
            Previous = withPrevious ? new PeriodTotals(3, 1, 2, 100, 10) : null,
            PreviousLabel = withPrevious ? "昨日" : null,
            StreakDays = 3,
            IdleGapMinutes = 5,
        };
    }

    static string[] Lines(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToArray();

    // ---------- 汇总 CSV ----------

    [Fact]
    public void BuildSummaryCsv_IncludesAllSections()
    {
        StatsSnapshot snap = BuildSnapshot();
        string[] lines = Lines(ExportService.BuildSummaryCsv(snap, ExportTime));

        Assert.Contains($"KeyTraceNext,版本,{AppConstants.Version}", lines);
        Assert.Contains("导出时间,2026-01-03 08:30:00", lines);
        // 标签包含逗号和引号，需要按 RFC 4180 转义
        Assert.Contains("时间范围,\"自定义, \"\"测试\"\"\"", lines);
        Assert.Contains("开始时间,2026-01-01 00:00:00", lines);
        Assert.Contains("结束时间(不含),2026-01-03 00:00:00", lines);

        Assert.Contains("[汇总],数值,单位", lines);
        Assert.Contains("按键次数,4,次", lines);
        Assert.Contains("鼠标点击,2,次", lines);
        Assert.Contains("滚轮格数,8,格", lines);
        Assert.Contains("滚轮事件,2,次", lines);
        Assert.Contains("横向滚轮格数,1,格", lines);
        Assert.Contains("鼠标移动距离,1234.5,px", lines);
        Assert.Contains("活跃时长,30,分钟（连续 5 分钟无输入视为空闲）", lines);
        Assert.Contains("连续活跃天数,3,天", lines);
        Assert.Contains("最近一次输入,2026-01-01 12:00:00,", lines);

        Assert.Contains("[与上一周期对比（昨日）],本周期,上一周期", lines);
        Assert.Contains("按键次数,4,3", lines);
        Assert.Contains("鼠标点击,2,1", lines);
        Assert.Contains("滚轮格数,8,2", lines);
        Assert.Contains("鼠标移动距离(px),1234.5,100", lines);
        Assert.Contains("活跃时长(分钟),30,10", lines);

        Assert.Contains("[按键分布],按键,按键码,次数,占比", lines);
        Assert.Contains($",{ExportService.KeyName(KeyCode.VcA)},VcA,3,75.0%", lines);
        Assert.Contains($",{ExportService.KeyName(KeyCode.VcSpace)},VcSpace,1,25.0%", lines);

        Assert.Contains("[鼠标按键分布],按键,次数,占比", lines);
        Assert.Contains(",鼠标左键,2,100.0%", lines);

        Assert.Contains("[组合键排行],组合键,次数", lines);
        Assert.Contains($",{ExportService.ComboName(snap.Combos[0])},2", lines);
        Assert.Contains(",Ctrl + A,2", lines);

        Assert.Contains("[按小时分布],小时,按键,点击", lines);
        Assert.Contains("10,4,2", lines);
        Assert.Contains("00,0,0", lines);

        Assert.Contains("[按日分布],日期,按键,点击,滚轮上,滚轮下,横向滚轮格数,移动距离(px)", lines);
        Assert.Contains("2026-01-01,4,2,5,3,1,1234.5", lines);
        Assert.Contains("2026-01-02,0,0,0,0,0,0", lines);
    }

    [Fact]
    public void BuildSummaryCsv_WithoutPrevious_OmitsComparisonSection()
    {
        string csv = ExportService.BuildSummaryCsv(BuildSnapshot(withPrevious: false), ExportTime);
        Assert.DoesNotContain("与上一周期对比", csv);
        Assert.Contains("[按键分布],按键,按键码,次数,占比", csv);
    }

    [Fact]
    public async Task ExportSummaryCsvAsync_WritesUtf8BomFile()
    {
        string path = Path.Combine(_dir, "summary.csv");
        await ExportService.ExportSummaryCsvAsync(path, BuildSnapshot());

        byte[] bytes = await File.ReadAllBytesAsync(path);
        Assert.True(bytes.Length > 3);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);

        string text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.Contains("时间范围,\"自定义, \"\"测试\"\"\"", text);
        Assert.Contains("按键次数,4,次", text);
    }

    // ---------- 完整 JSON ----------

    [Fact]
    public async Task ExportJsonAsync_WritesCamelCaseUnescapedDocument()
    {
        string path = Path.Combine(_dir, "summary.json");
        await ExportService.ExportJsonAsync(path, BuildSnapshot());

        byte[] bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);

        string raw = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.Contains("自定义", raw);
        Assert.DoesNotContain("\\u81ea", raw);

        using JsonDocument doc = JsonDocument.Parse(raw);
        JsonElement root = doc.RootElement;
        Assert.Equal("KeyTraceNext", root.GetProperty("app").GetString());
        Assert.Equal(AppConstants.Version, root.GetProperty("version").GetString());
        Assert.True(root.TryGetProperty("exportedAt", out JsonElement exportedAt));
        Assert.False(string.IsNullOrWhiteSpace(exportedAt.GetString()));

        JsonElement range = root.GetProperty("range");
        Assert.Equal("自定义, \"测试\"", range.GetProperty("label").GetString());
        Assert.Equal("2026-01-01 00:00:00", range.GetProperty("startLocal").GetString());
        Assert.Equal("2026-01-03 00:00:00", range.GetProperty("endLocalExclusive").GetString());
        Assert.Equal(2, range.GetProperty("days").GetInt32());

        JsonElement summary = root.GetProperty("summary");
        Assert.Equal(4, summary.GetProperty("keyPresses").GetInt64());
        Assert.Equal(2, summary.GetProperty("mouseClicks").GetInt64());
        Assert.Equal(5, summary.GetProperty("wheelUp").GetInt64());
        Assert.Equal(3, summary.GetProperty("wheelDown").GetInt64());
        Assert.Equal(2, summary.GetProperty("wheelEvents").GetInt64());
        Assert.Equal(1, summary.GetProperty("wheelHorizontalSteps").GetInt64());
        Assert.Equal(1, summary.GetProperty("wheelHorizontalEvents").GetInt64());
        Assert.Equal(1234.5, summary.GetProperty("moveDistancePx").GetDouble());
        Assert.Equal(30, summary.GetProperty("activeMinutes").GetInt64());
        Assert.Equal(5, summary.GetProperty("idleGapMinutes").GetInt32());
        Assert.Equal(3, summary.GetProperty("streakDays").GetInt32());
        Assert.Equal("2026-01-01 12:00:00", summary.GetProperty("lastEventLocal").GetString());

        JsonElement previous = root.GetProperty("previous");
        Assert.Equal("昨日", previous.GetProperty("label").GetString());
        Assert.Equal(3, previous.GetProperty("keyPresses").GetInt64());
        Assert.Equal(1, previous.GetProperty("mouseClicks").GetInt64());
        Assert.Equal(2, previous.GetProperty("wheelSteps").GetInt64());
        Assert.Equal(100, previous.GetProperty("moveDistancePx").GetDouble());
        Assert.Equal(10, previous.GetProperty("activeMinutes").GetInt64());

        JsonElement keys = root.GetProperty("keys");
        Assert.Equal(2, keys.GetArrayLength());
        Assert.Equal(ExportService.KeyName(KeyCode.VcA), keys[0].GetProperty("key").GetString());
        Assert.Equal("VcA", keys[0].GetProperty("code").GetString());
        Assert.Equal(3, keys[0].GetProperty("count").GetInt64());
        Assert.Equal(0.75, keys[0].GetProperty("share").GetDouble(), 6);
        Assert.Equal("VcSpace", keys[1].GetProperty("code").GetString());
        Assert.Equal(0.25, keys[1].GetProperty("share").GetDouble(), 6);

        JsonElement buttons = root.GetProperty("buttons");
        Assert.Equal(1, buttons.GetArrayLength());
        Assert.Equal("鼠标左键", buttons[0].GetProperty("button").GetString());
        Assert.Equal(2, buttons[0].GetProperty("count").GetInt64());
        Assert.Equal(1.0, buttons[0].GetProperty("share").GetDouble(), 6);

        JsonElement combos = root.GetProperty("combos");
        Assert.Equal(1, combos.GetArrayLength());
        Assert.Equal("Ctrl + A", combos[0].GetProperty("combo").GetString());
        Assert.Equal(ExportService.KeyName(KeyCode.VcA), combos[0].GetProperty("key").GetString());
        Assert.Equal(1, combos[0].GetProperty("mods").GetInt32());
        Assert.Equal(2, combos[0].GetProperty("count").GetInt64());

        JsonElement hourly = root.GetProperty("hourly");
        Assert.Equal(24, hourly.GetArrayLength());
        Assert.Equal(10, hourly[10].GetProperty("hour").GetInt32());
        Assert.Equal(4, hourly[10].GetProperty("keys").GetInt64());
        Assert.Equal(2, hourly[10].GetProperty("clicks").GetInt64());

        JsonElement daily = root.GetProperty("daily");
        Assert.Equal(2, daily.GetArrayLength());
        Assert.Equal("2026-01-01", daily[0].GetProperty("date").GetString());
        Assert.Equal(4, daily[0].GetProperty("keys").GetInt64());
        Assert.Equal(2, daily[0].GetProperty("clicks").GetInt64());
        Assert.Equal(5, daily[0].GetProperty("wheelUp").GetInt64());
        Assert.Equal(3, daily[0].GetProperty("wheelDown").GetInt64());
        Assert.Equal(1, daily[0].GetProperty("wheelHorizontalSteps").GetInt64());
        Assert.Equal(1234.5, daily[0].GetProperty("moveDistancePx").GetDouble());
        Assert.Equal("2026-01-02", daily[1].GetProperty("date").GetString());
        Assert.Equal(0, daily[1].GetProperty("keys").GetInt64());
    }

    [Fact]
    public async Task ExportJsonAsync_NullPreviousAndLastEvent_SerializeAsNull()
    {
        StatsSnapshot snap = BuildSnapshot(withPrevious: false);
        StatsSnapshot noLastEvent = new()
        {
            StartLocal = snap.StartLocal,
            EndLocalExclusive = snap.EndLocalExclusive,
            Label = snap.Label,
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
            Hourly = snap.Hourly,
            Daily = snap.Daily,
            Combos = [],
            IdleGapMinutes = 5,
        };
        string path = Path.Combine(_dir, "empty.json");
        await ExportService.ExportJsonAsync(path, noLastEvent);

        string json = await File.ReadAllTextAsync(path);
        using JsonDocument doc = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("previous").ValueKind);
        Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("summary").GetProperty("lastEventLocal").ValueKind);
        Assert.Equal(0, doc.RootElement.GetProperty("keys").GetArrayLength());
        Assert.Equal(0, doc.RootElement.GetProperty("combos").GetArrayLength());
    }

    // ---------- 原始事件 CSV ----------

    long At(int hour, int minute, int second) => TimeUtil.ToUnixMs(_day.AddHours(hour).AddMinutes(minute).AddSeconds(second));

    async Task<StorageService> SeedEventsAsync()
    {
        StorageService storage = new(_dbPath);
        await storage.SaveBatchAsync(
            [new KeyEventRecord(At(10, 0, 0), RecordType.Pressed, KeyCode.VcA, (int)EventMask.LeftShift)],
            [
                new MouseEventRecord(At(10, 0, 1), RecordType.Pressed, MouseButton.Button1, 12, 34, 0),
                new MouseEventRecord(At(10, 0, 2), RecordType.Wheel, MouseButton.Button1, 5, 6, -2),
                new MouseEventRecord(At(10, 0, 3), RecordType.HorizontalWheel, MouseButton.Button1, 7, 8, 3),
            ],
            []);
        return storage;
    }

    EventQuery DayQuery() => new()
    {
        StartLocal = _day,
        EndLocalExclusive = _day.AddDays(1),
    };

    [Fact]
    public async Task ExportEventsCsvAsync_WritesAllKindsInCsv()
    {
        StorageService storage = await SeedEventsAsync();
        string path = Path.Combine(_dir, "events.csv");

        int rows = await ExportService.ExportEventsCsvAsync(storage, DayQuery(), path);
        Assert.Equal(4, rows);

        byte[] bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);
        string[] lines = Lines(Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
        Assert.Equal(5, lines.Length);
        Assert.Equal("时间,类型,名称,详情,X,Y,滚轮值", lines[0]);

        string stamp = _day.ToString("yyyy-MM-dd");
        Assert.Equal($"{stamp} 10:00:03,滚轮,横向滚轮,向右滚动 3 格,7,8,3", lines[1]);
        Assert.Equal($"{stamp} 10:00:02,滚轮,滚轮,向下滚动 2 格,5,6,-2", lines[2]);
        Assert.Equal($"{stamp} 10:00:01,鼠标,鼠标左键,按下,12,34,", lines[3]);
        Assert.Equal($"{stamp} 10:00:00,键盘,{ExportService.KeyName(KeyCode.VcA)},按下 · Shift,,,", lines[4]);
    }

    [Fact]
    public async Task ExportEventsCsvAsync_RespectsFiltersAndAnchor()
    {
        StorageService storage = await SeedEventsAsync();

        string wheelPath = Path.Combine(_dir, "wheel.csv");
        int wheelRows = await ExportService.ExportEventsCsvAsync(storage, new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            Kind = EventFilterKind.Wheel,
        }, wheelPath);
        Assert.Equal(2, wheelRows);
        string[] wheelLines = Lines(await File.ReadAllTextAsync(wheelPath));
        Assert.Equal(3, wheelLines.Length);
        Assert.All(wheelLines.Skip(1), line => Assert.StartsWith($"{_day:yyyy-MM-dd} 10:00:0", line));
        Assert.Contains(wheelLines, line => line.Contains("向下滚动 2 格"));

        string anchorPath = Path.Combine(_dir, "anchor.csv");
        int anchorRows = await ExportService.ExportEventsCsvAsync(storage, new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            NotAfterLocal = _day.AddHours(10).AddSeconds(1),
        }, anchorPath);
        Assert.Equal(2, anchorRows);
        string[] anchorLines = Lines(await File.ReadAllTextAsync(anchorPath));
        Assert.Equal(3, anchorLines.Length);
        Assert.Contains(anchorLines, line => line.Contains(",鼠标,鼠标左键,按下,12,34,"));
        Assert.Contains(anchorLines, line => line.Contains(",键盘,"));

        string nonePath = Path.Combine(_dir, "none.csv");
        int noneRows = await ExportService.ExportEventsCsvAsync(storage, new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            IncludeKeys = true,
            KeyCodes = [KeyCode.VcSpace],
            IncludeButtons = false,
            IncludeWheel = false,
        }, nonePath);
        Assert.Equal(0, noneRows);
        string[] noneLines = Lines(await File.ReadAllTextAsync(nonePath));
        Assert.Single(noneLines);
        Assert.Equal("时间,类型,名称,详情,X,Y,滚轮值", noneLines[0]);
    }
}
