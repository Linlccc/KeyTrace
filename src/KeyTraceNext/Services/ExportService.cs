using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using KeyTraceNext.Native;
using Microsoft.Data.Sqlite;

namespace KeyTraceNext.Services;

// ---------- JSON 导出模型（System.Text.Json 源生成，保证 NativeAOT 可用） ----------

public sealed class ExportDocument
{
    public string App { get; set; } = AppConstants.AppName;
    public string Version { get; set; } = AppConstants.Version;
    public string ExportedAt { get; set; } = "";
    public ExportRange Range { get; set; } = new();
    public ExportSummary Summary { get; set; } = new();
    public ExportPeriod? Previous { get; set; }
    public List<ExportKeyCount> Keys { get; set; } = [];
    public List<ExportButtonCount> Buttons { get; set; } = [];
    public List<ExportComboCount> Combos { get; set; } = [];
    public List<ExportHour> Hourly { get; set; } = [];
    public List<ExportDay> Daily { get; set; } = [];
}

public sealed class ExportRange
{
    public string Label { get; set; } = "";
    public string StartLocal { get; set; } = "";
    public string EndLocalExclusive { get; set; } = "";
    public int Days { get; set; }
}

public sealed class ExportPeriod
{
    public string Label { get; set; } = "";
    public long KeyPresses { get; set; }
    public long MouseClicks { get; set; }
    public long WheelSteps { get; set; }
    public double MoveDistancePx { get; set; }
    public long ActiveMinutes { get; set; }
}

public sealed class ExportSummary
{
    public long KeyPresses { get; set; }
    public long MouseClicks { get; set; }
    public long WheelUp { get; set; }
    public long WheelDown { get; set; }
    public long WheelEvents { get; set; }
    public long WheelHorizontalSteps { get; set; }
    public long WheelHorizontalEvents { get; set; }
    public double MoveDistancePx { get; set; }
    public long ActiveMinutes { get; set; }
    public int IdleGapMinutes { get; set; }
    public int StreakDays { get; set; }
    public string? LastEventLocal { get; set; }
}

public sealed class ExportKeyCount
{
    public string Key { get; set; } = "";
    public string Code { get; set; } = "";
    public long Count { get; set; }
    public double Share { get; set; }
}

public sealed class ExportButtonCount
{
    public string Button { get; set; } = "";
    public long Count { get; set; }
    public double Share { get; set; }
}

public sealed class ExportComboCount
{
    public string Combo { get; set; } = "";
    public string Key { get; set; } = "";
    public int Mods { get; set; }
    public long Count { get; set; }
}

public sealed class ExportHour
{
    public int Hour { get; set; }
    public long Keys { get; set; }
    public long Clicks { get; set; }
}

public sealed class ExportDay
{
    public string Date { get; set; } = "";
    public long Keys { get; set; }
    public long Clicks { get; set; }
    public long WheelUp { get; set; }
    public long WheelDown { get; set; }
    public long WheelHorizontalSteps { get; set; }
    public double MoveDistancePx { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ExportDocument))]
internal partial class ExportJsonContext : JsonSerializerContext;

/// <summary>数据导出：汇总 CSV、完整 JSON 与原始事件 CSV。</summary>
public static class ExportService
{
    static readonly UTF8Encoding s_utf8Bom = new(encoderShouldEmitUTF8Identifier: true);

    /// <summary>按键/鼠标按键的显示名称（与界面一致）。</summary>
    public static string KeyName(KeyCode key) => KeyCatalog.GetKeyName(key);

    public static string ButtonName(MouseButton button) => button switch
    {
        MouseButton.Button1 => "鼠标左键",
        MouseButton.Button2 => "鼠标右键",
        MouseButton.Button3 => "鼠标中键",
        MouseButton.Button4 => "鼠标侧键 1",
        MouseButton.Button5 => "鼠标侧键 2",
        _ => "鼠标",
    };

    public static string ComboName(ComboCount combo) => Hotkeys.ComboPrefix(combo.Mods) + KeyCatalog.GetKeyName(combo.Key);

    public static ExportDocument BuildDocument(StatsSnapshot snap, DateTime exportedAtLocal)
    {
        ExportDocument doc = new()
        {
            ExportedAt = exportedAtLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            Range = new ExportRange
            {
                Label = snap.Label,
                StartLocal = snap.StartLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                EndLocalExclusive = snap.EndLocalExclusive.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                Days = snap.SpanDays,
            },
            Summary = new ExportSummary
            {
                KeyPresses = snap.KeyPresses,
                MouseClicks = snap.MouseClicks,
                WheelUp = snap.WheelUp,
                WheelDown = snap.WheelDown,
                WheelEvents = snap.WheelEvents,
                WheelHorizontalSteps = snap.WheelHorizontalSteps,
                WheelHorizontalEvents = snap.WheelHorizontalEvents,
                MoveDistancePx = snap.MoveDistancePx,
                ActiveMinutes = snap.ActiveMinutes,
                IdleGapMinutes = snap.IdleGapMinutes,
                StreakDays = snap.StreakDays,
                LastEventLocal = snap.LastEventLocal?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            },
            Previous = snap.Previous is { } prev
                ? new ExportPeriod
                {
                    Label = snap.PreviousLabel ?? "",
                    KeyPresses = prev.KeyPresses,
                    MouseClicks = prev.MouseClicks,
                    WheelSteps = prev.WheelSteps,
                    MoveDistancePx = prev.MoveDistancePx,
                    ActiveMinutes = prev.ActiveMinutes,
                }
                : null,
        };
        foreach (KeyCount k in snap.Keys)
        {
            doc.Keys.Add(new ExportKeyCount
            {
                Key = KeyCatalog.GetKeyName(k.Key),
                Code = k.Key.ToString(),
                Count = k.Count,
                Share = snap.KeyPresses > 0 ? Math.Round((double)k.Count / snap.KeyPresses, 6) : 0,
            });
        }
        foreach (ButtonCount b in snap.Buttons)
        {
            doc.Buttons.Add(new ExportButtonCount
            {
                Button = ButtonName(b.Button),
                Count = b.Count,
                Share = snap.MouseClicks > 0 ? Math.Round((double)b.Count / snap.MouseClicks, 6) : 0,
            });
        }
        foreach (ComboCount c in snap.Combos)
        {
            doc.Combos.Add(new ExportComboCount
            {
                Combo = ComboPrefixText(c),
                Key = KeyCatalog.GetKeyName(c.Key),
                Mods = c.Mods,
                Count = c.Count,
            });
        }
        foreach (HourlyBucket h in snap.Hourly)
            doc.Hourly.Add(new ExportHour { Hour = h.Hour, Keys = h.Keys, Clicks = h.Clicks });
        foreach (DailyBucket d in snap.Daily)
        {
            doc.Daily.Add(new ExportDay
            {
                Date = d.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Keys = d.Keys,
                Clicks = d.Clicks,
                WheelUp = d.WheelUp,
                WheelDown = d.WheelDown,
                WheelHorizontalSteps = d.WheelHorizontalSteps,
                MoveDistancePx = d.MoveDistancePx,
            });
        }
        return doc;
    }

    static string ComboPrefixText(ComboCount c) => Hotkeys.ComboPrefix(c.Mods) + KeyCatalog.GetKeyName(c.Key);

    static string CsvCell(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.IndexOfAny([',', '"', '\n', '\r']) < 0) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    static string CsvRow(params string[] cells) => string.Join(",", cells.Select(CsvCell));

    static string Pct(double part, double total) => total <= 0 ? "0.0%" : (part / total * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    public static string BuildSummaryCsv(StatsSnapshot snap, DateTime exportedAtLocal)
    {
        StringBuilder sb = new();
        string Inv(DateTime t) => t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        string Dbl(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        sb.AppendLine(CsvRow("KeyTraceNext", "版本", AppConstants.Version));
        sb.AppendLine(CsvRow("导出时间", Inv(exportedAtLocal)));
        sb.AppendLine(CsvRow("时间范围", snap.Label));
        sb.AppendLine(CsvRow("开始时间", Inv(snap.StartLocal)));
        sb.AppendLine(CsvRow("结束时间(不含)", Inv(snap.EndLocalExclusive)));
        sb.AppendLine();

        sb.AppendLine(CsvRow("[汇总]", "数值", "单位"));
        sb.AppendLine(CsvRow("按键次数", snap.KeyPresses.ToString(CultureInfo.InvariantCulture), "次"));
        sb.AppendLine(CsvRow("鼠标点击", snap.MouseClicks.ToString(CultureInfo.InvariantCulture), "次"));
        sb.AppendLine(CsvRow("滚轮格数", snap.WheelSteps.ToString(CultureInfo.InvariantCulture), "格"));
        sb.AppendLine(CsvRow("滚轮事件", snap.WheelEvents.ToString(CultureInfo.InvariantCulture), "次"));
        sb.AppendLine(CsvRow("横向滚轮格数", snap.WheelHorizontalSteps.ToString(CultureInfo.InvariantCulture), "格"));
        sb.AppendLine(CsvRow("鼠标移动距离", Dbl(snap.MoveDistancePx), "px"));
        sb.AppendLine(CsvRow("活跃时长", snap.ActiveMinutes.ToString(CultureInfo.InvariantCulture), $"分钟（连续 {snap.IdleGapMinutes} 分钟无输入视为空闲）"));
        sb.AppendLine(CsvRow("连续活跃天数", snap.StreakDays.ToString(CultureInfo.InvariantCulture), "天"));
        sb.AppendLine(CsvRow("最近一次输入", snap.LastEventLocal is { } last ? Inv(last) : "", ""));
        sb.AppendLine();

        if (snap.Previous is { } prev)
        {
            sb.AppendLine(CsvRow($"[与上一周期对比（{snap.PreviousLabel ?? "上一周期"}）]", "本周期", "上一周期"));
            sb.AppendLine(CsvRow("按键次数", snap.KeyPresses.ToString(CultureInfo.InvariantCulture), prev.KeyPresses.ToString(CultureInfo.InvariantCulture)));
            sb.AppendLine(CsvRow("鼠标点击", snap.MouseClicks.ToString(CultureInfo.InvariantCulture), prev.MouseClicks.ToString(CultureInfo.InvariantCulture)));
            sb.AppendLine(CsvRow("滚轮格数", snap.WheelSteps.ToString(CultureInfo.InvariantCulture), prev.WheelSteps.ToString(CultureInfo.InvariantCulture)));
            sb.AppendLine(CsvRow("鼠标移动距离(px)", Dbl(snap.MoveDistancePx), Dbl(prev.MoveDistancePx)));
            sb.AppendLine(CsvRow("活跃时长(分钟)", snap.ActiveMinutes.ToString(CultureInfo.InvariantCulture), prev.ActiveMinutes.ToString(CultureInfo.InvariantCulture)));
            sb.AppendLine();
        }

        sb.AppendLine(CsvRow("[按键分布]", "按键", "按键码", "次数", "占比"));
        foreach (KeyCount k in snap.Keys)
            sb.AppendLine(CsvRow("", KeyCatalog.GetKeyName(k.Key), k.Key.ToString(), k.Count.ToString(CultureInfo.InvariantCulture), Pct(k.Count, snap.KeyPresses)));
        sb.AppendLine();

        sb.AppendLine(CsvRow("[鼠标按键分布]", "按键", "次数", "占比"));
        foreach (ButtonCount b in snap.Buttons)
            sb.AppendLine(CsvRow("", ButtonName(b.Button), b.Count.ToString(CultureInfo.InvariantCulture), Pct(b.Count, snap.MouseClicks)));
        sb.AppendLine();

        sb.AppendLine(CsvRow("[组合键排行]", "组合键", "次数"));
        foreach (ComboCount c in snap.Combos)
            sb.AppendLine(CsvRow("", ComboPrefixText(c), c.Count.ToString(CultureInfo.InvariantCulture)));
        sb.AppendLine();

        sb.AppendLine(CsvRow("[按小时分布]", "小时", "按键", "点击"));
        foreach (HourlyBucket h in snap.Hourly)
            sb.AppendLine(CsvRow(h.Hour.ToString("00", CultureInfo.InvariantCulture), h.Keys.ToString(CultureInfo.InvariantCulture), h.Clicks.ToString(CultureInfo.InvariantCulture)));
        sb.AppendLine();

        sb.AppendLine(CsvRow("[按日分布]", "日期", "按键", "点击", "滚轮上", "滚轮下", "横向滚轮格数", "移动距离(px)"));
        foreach (DailyBucket d in snap.Daily)
        {
            sb.AppendLine(CsvRow(
                d.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                d.Keys.ToString(CultureInfo.InvariantCulture),
                d.Clicks.ToString(CultureInfo.InvariantCulture),
                d.WheelUp.ToString(CultureInfo.InvariantCulture),
                d.WheelDown.ToString(CultureInfo.InvariantCulture),
                d.WheelHorizontalSteps.ToString(CultureInfo.InvariantCulture),
                Dbl(d.MoveDistancePx)));
        }
        return sb.ToString();
    }

    public static async Task ExportSummaryCsvAsync(string path, StatsSnapshot snapshot, CancellationToken ct = default)
    {
        string csv = BuildSummaryCsv(snapshot, DateTime.Now);
        await File.WriteAllTextAsync(path, csv, s_utf8Bom, ct).ConfigureAwait(false);
    }

    public static async Task ExportJsonAsync(string path, StatsSnapshot snapshot, CancellationToken ct = default)
    {
        ExportDocument doc = BuildDocument(snapshot, DateTime.Now);
        JsonSerializerOptions options = new(ExportJsonContext.Default.Options)
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        ExportJsonContext context = new(options);
        string json = JsonSerializer.Serialize(doc, context.ExportDocument);
        await File.WriteAllTextAsync(path, json, s_utf8Bom, ct).ConfigureAwait(false);
    }

    /// <summary>导出符合筛选条件的原始事件明细为 CSV，返回导出行数。</summary>
    public static async Task<int> ExportEventsCsvAsync(StorageService storage, EventQuery query, string path, CancellationToken ct = default)
    {
        long start = TimeUtil.ToUnixMs(query.StartLocal);
        long end = TimeUtil.ToUnixMs(query.EndLocalExclusive);
        long anchorTime = query.NotAfterLocal is { } notAfter ? TimeUtil.ToUnixMs(notAfter) : long.MaxValue;
        bool includeKeys = query.IncludeKeys && query.Kind is EventFilterKind.All or EventFilterKind.Key;
        bool includeButtons = query.IncludeButtons && query.Kind is EventFilterKind.All or EventFilterKind.Mouse;
        bool includeWheel = query.IncludeWheel && query.Kind is EventFilterKind.All or EventFilterKind.Wheel;
        if (includeKeys && query.KeyCodes is { Count: 0 }) includeKeys = false;
        if (includeButtons && query.Buttons is { Count: 0 }) includeButtons = false;

        List<string> parts = [];
        const string range = "time >= $s AND time < $e AND time <= $anchor";
        if (includeKeys)
        {
            string keyFilter = query.KeyCodes is { } kc ? " AND key_code IN (" + string.Join(",", kc.Select(k => ((int)k).ToString(CultureInfo.InvariantCulture))) + ")" : "";
            parts.Add("SELECT 0 AS src, id, time, type, key_code AS a, mask AS b, 0 AS x, 0 AS y FROM key_events WHERE " + range + keyFilter);
        }
        if (includeButtons || includeWheel)
        {
            List<string> mouseConds = [];
            if (includeButtons)
            {
                string buttonFilter = query.Buttons is { } bc ? " AND button IN (" + string.Join(",", bc.Select(b => ((int)b).ToString(CultureInfo.InvariantCulture))) + ")" : "";
                mouseConds.Add("(type IN (0, 1)" + buttonFilter + ")");
            }
            if (includeWheel) mouseConds.Add("type IN (2, 3)");
            parts.Add("SELECT 1 AS src, id, time, type, button AS a, delta AS b, x, y FROM mouse_events WHERE " + range + " AND (" + string.Join(" OR ", mouseConds) + ")");
        }

        await using FileStream fs = new(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        await using StreamWriter writer = new(fs, s_utf8Bom);
        await writer.WriteLineAsync(CsvRow("时间", "类型", "名称", "详情", "X", "Y", "滚轮值")).ConfigureAwait(false);
        if (parts.Count == 0) return 0;

        string union = string.Join(" UNION ALL ", parts);
        int count = 0;
        using SqliteConnection conn = new(new SqliteConnectionStringBuilder { DataSource = storage.DatabasePath, Pooling = false }.ToString());
        conn.Open();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT src, type, a, b, x, y, time FROM (" + union + ") ORDER BY time DESC, src ASC, id DESC";
        cmd.Parameters.AddWithValue("$s", start);
        cmd.Parameters.AddWithValue("$e", end);
        cmd.Parameters.AddWithValue("$anchor", anchorTime);
        using SqliteDataReader rd = cmd.ExecuteReader();
        while (rd.Read())
        {
            ct.ThrowIfCancellationRequested();
            int src = rd.GetInt32(0);
            RecordType type = (RecordType)rd.GetInt32(1);
            int a = rd.GetInt32(2);
            int b = rd.GetInt32(3);
            int x = rd.GetInt32(4);
            int y = rd.GetInt32(5);
            DateTime local = TimeUtil.FromUnixMs(rd.GetInt64(6));
            string timeText = local.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            if (src == 0)
            {
                KeyCode code = (KeyCode)a;
                await writer.WriteLineAsync(CsvRow(timeText, "键盘", KeyCatalog.GetKeyName(code), StorageService.FormatKeyDetail(type, code, (EventMask)b), "", "", "")).ConfigureAwait(false);
            }
            else if (type is RecordType.Wheel or RecordType.HorizontalWheel)
            {
                string name = type == RecordType.Wheel ? "滚轮" : "横向滚轮";
                string dir = type == RecordType.Wheel ? (b >= 0 ? "向上" : "向下") : (b >= 0 ? "向右" : "向左");
                await writer.WriteLineAsync(CsvRow(timeText, "滚轮", name, $"{dir}滚动 {Math.Abs(b)} 格", x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture), b.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
            }
            else
            {
                string action = type == RecordType.Pressed ? "按下" : "释放";
                await writer.WriteLineAsync(CsvRow(timeText, "鼠标", ButtonName((MouseButton)a), action, x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture), "")).ConfigureAwait(false);
            }
            count++;
        }
        return count;
    }
}
