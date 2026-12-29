using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using KeyTrace.Native;

namespace KeyTrace.Services;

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

    const string TimestampFormat = "yyyy-MM-dd HH:mm:ss";

    static readonly ExportJsonContext s_json = new(new JsonSerializerOptions(ExportJsonContext.Default.Options)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });

    public static ExportDocument BuildDocument(StatsSnapshot snap, DateTime exportedAtLocal)
    {
        ExportDocument doc = new()
        {
            ExportedAt = exportedAtLocal.ToString(TimestampFormat, CultureInfo.InvariantCulture),
            Range = new ExportRange
            {
                Label = snap.Label,
                StartLocal = snap.StartLocal.ToString(TimestampFormat, CultureInfo.InvariantCulture),
                EndLocalExclusive = snap.EndLocalExclusive.ToString(TimestampFormat, CultureInfo.InvariantCulture),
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
                LastEventLocal = snap.LastEventLocal?.ToString(TimestampFormat, CultureInfo.InvariantCulture),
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
                Button = KeyCatalog.GetButtonTitle(b.Button),
                Count = b.Count,
                Share = snap.MouseClicks > 0 ? Math.Round((double)b.Count / snap.MouseClicks, 6) : 0,
            });
        }
        foreach (ComboCount c in snap.Combos)
        {
            doc.Combos.Add(new ExportComboCount
            {
                Combo = KeyCatalog.GetComboName(c),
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

    static string CsvCell(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.IndexOfAny([',', '"', '\n', '\r']) < 0) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    static string CsvRow(params IEnumerable<object?> cells) => string.Join(",", cells.Select(cell => CsvCell(cell switch
    {
        null => "",
        DateTime time => time.ToString(TimestampFormat, CultureInfo.InvariantCulture),
        double number => number.ToString("0.##", CultureInfo.InvariantCulture),
        IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
        _ => cell.ToString(),
    })));

    static string Pct(double part, double total) => total <= 0 ? "0.0%" : (part / total * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    /// <summary>分节 CSV：每节首行为“[节名], 列名…”，明细行首列留空，与列名对齐。</summary>
    public static string BuildSummaryCsv(StatsSnapshot snap, DateTime exportedAtLocal)
    {
        StringBuilder sb = new();
        void Row(params IEnumerable<object?> cells) => sb.AppendLine(CsvRow(cells));

        Row("KeyTrace", "版本", AppConstants.Version);
        Row("导出时间", exportedAtLocal);
        Row("时间范围", snap.Label);
        Row("开始时间", snap.StartLocal);
        Row("结束时间(不含)", snap.EndLocalExclusive);
        sb.AppendLine();

        Row("[汇总]", "数值", "单位");
        Row("按键次数", snap.KeyPresses, "次");
        Row("鼠标点击", snap.MouseClicks, "次");
        Row("滚轮格数", snap.WheelSteps, "格");
        Row("滚轮事件", snap.WheelEvents, "次");
        Row("横向滚轮格数", snap.WheelHorizontalSteps, "格");
        Row("鼠标移动距离", snap.MoveDistancePx, "px");
        Row("活跃时长", snap.ActiveMinutes, $"分钟（连续 {snap.IdleGapMinutes} 分钟无输入视为空闲）");
        Row("连续活跃天数", snap.StreakDays, "天");
        Row("最近一次输入", snap.LastEventLocal, "");
        sb.AppendLine();

        if (snap.Previous is { } prev)
        {
            Row($"[与上一周期对比（{snap.PreviousLabel ?? "上一周期"}）]", "本周期", "上一周期");
            Row("按键次数", snap.KeyPresses, prev.KeyPresses);
            Row("鼠标点击", snap.MouseClicks, prev.MouseClicks);
            Row("滚轮格数", snap.WheelSteps, prev.WheelSteps);
            Row("鼠标移动距离(px)", snap.MoveDistancePx, prev.MoveDistancePx);
            Row("活跃时长(分钟)", snap.ActiveMinutes, prev.ActiveMinutes);
            sb.AppendLine();
        }

        Row("[按键分布]", "按键", "按键码", "次数", "占比");
        foreach (KeyCount k in snap.Keys) Row("", KeyCatalog.GetKeyName(k.Key), k.Key.ToString(), k.Count, Pct(k.Count, snap.KeyPresses));
        sb.AppendLine();

        Row("[鼠标按键分布]", "按键", "次数", "占比");
        foreach (ButtonCount b in snap.Buttons) Row("", KeyCatalog.GetButtonTitle(b.Button), b.Count, Pct(b.Count, snap.MouseClicks));
        sb.AppendLine();

        Row("[组合键排行]", "组合键", "次数");
        foreach (ComboCount c in snap.Combos) Row("", KeyCatalog.GetComboName(c), c.Count);
        sb.AppendLine();

        Row("[按小时分布]", "小时", "按键", "点击");
        foreach (HourlyBucket h in snap.Hourly) Row("", h.Hour.ToString("00", CultureInfo.InvariantCulture), h.Keys, h.Clicks);
        sb.AppendLine();

        Row("[按日分布]", "日期", "按键", "点击", "滚轮上", "滚轮下", "横向滚轮格数", "移动距离(px)");
        foreach (DailyBucket d in snap.Daily)
            Row("", d.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), d.Keys, d.Clicks, d.WheelUp, d.WheelDown, d.WheelHorizontalSteps, d.MoveDistancePx);
        return sb.ToString();
    }

    public static Task ExportSummaryCsvAsync(string path, StatsSnapshot snapshot, CancellationToken ct = default)
        => File.WriteAllTextAsync(path, BuildSummaryCsv(snapshot, DateTime.Now), s_utf8Bom, ct);

    /// <summary>JSON 按 RFC 8259 不写 BOM；CSV 保留 BOM 以便 Excel 正确识别中文。</summary>
    public static Task ExportJsonAsync(string path, StatsSnapshot snapshot, CancellationToken ct = default)
        => File.WriteAllTextAsync(path, JsonSerializer.Serialize(BuildDocument(snapshot, DateTime.Now), s_json.ExportDocument), ct);

    /// <summary>导出符合筛选条件的原始事件明细为 CSV，返回导出行数。</summary>
    public static Task<int> ExportEventsCsvAsync(StorageService storage, EventQuery query, string path, CancellationToken ct = default) => Task.Run(() =>
    {
        using StreamWriter writer = new(path, append: false, s_utf8Bom);
        writer.WriteLine(CsvRow("时间", "类型", "名称", "详情", "X", "Y", "滚轮值"));
        int count = 0;
        foreach (RecordedEvent item in storage.EnumerateEvents(query))
        {
            ct.ThrowIfCancellationRequested();
            writer.WriteLine(CsvRow(item.LocalTime, item.KindLabel, item.Title, item.Action,
                item.Position?.X, item.Position?.Y, (item as RecordedWheel)?.Steps));
            count++;
        }
        return count;
    }, ct);
}
