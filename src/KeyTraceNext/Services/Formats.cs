using System.Globalization;

namespace KeyTraceNext.Services;

/// <summary>界面显示用的数字、时间与单位格式化。</summary>
public static class Fmt
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly string[] Weekdays = ["周日", "周一", "周二", "周三", "周四", "周五", "周六"];

    /// <summary>96 DPI 下 1 像素对应的物理长度（米）。</summary>
    public const double PixelsPerMeter = 96.0 / 0.0254;

    public static string Num(long value) => value.ToString("N0", Inv);

    public static string Num(long value, string format) => value.ToString(format, Inv);

    public static string Compact(long value)
    {
        if (value >= 100_000_000) return (value / 100_000_000.0).ToString("0.##", Inv) + "亿";
        if (value >= 10_000) return (value / 10_000.0).ToString(value >= 1_000_000 ? "0" : "0.#", Inv) + "万";
        return value.ToString("N0", Inv);
    }

    public static string Pct(long part, long total)
    {
        if (total <= 0) return "0%";
        return Pct((double)part / total);
    }

    public static string Pct(double ratio)
    {
        if (ratio <= 0) return "0%";
        double p = ratio * 100;
        return p.ToString(p >= 99.95 || p < 10 ? "0.#" : "0.#", Inv) + "%";
    }

    public static double PxToMeters(double px) => px / PixelsPerMeter;

    public static (string Value, string Unit) Distance(double px)
    {
        double meters = PxToMeters(px);
        if (meters >= 1000) return ((meters / 1000).ToString(meters >= 100_000 ? "N0" : "0.##", Inv), "km");
        return (Math.Round(meters).ToString("N0", Inv), "m");
    }

    public static string DistanceText(double px)
    {
        (string value, string unit) = Distance(px);
        return value + " " + unit;
    }

    public static string FootballFields(double px)
    {
        double fields = PxToMeters(px) / 105.0;
        if (fields < 0.1) return "不足 0.1";
        return fields >= 100 ? fields.ToString("N0", Inv) : fields.ToString("0.#", Inv);
    }

    public static string Duration(long minutes)
    {
        if (minutes <= 0) return "0 分钟";
        if (minutes < 60) return $"{minutes} 分钟";
        long hours = minutes / 60;
        long rest = minutes % 60;
        return rest == 0 ? $"{hours} 小时" : $"{hours} 小时 {rest} 分";
    }

    public static string PerMinute(long total, long activeMinutes)
        => activeMinutes <= 0 ? "0" : Math.Round((double)total / activeMinutes).ToString("N0", Inv);

    public static string ShortDate(DateOnly date) => date.ToString("M月d日", Inv);

    public static string ShortDate(DateTime date) => date.ToString("M月d日", Inv);

    public static string DateSlash(DateOnly date) => date.ToString("M/d", Inv);

    public static string DateFull(DateOnly date) => date.ToString("yyyy年M月d日", Inv);

    public static string Weekday(DateOnly date) => Weekdays[(int)date.DayOfWeek];

    public static string Weekday(DateTime date) => Weekdays[(int)date.DayOfWeek];

    public static string HourRange(int hour) => $"{hour:00}:00 – {(hour + 1) % 24:00}:00";

    public static string Signed(long value) => value > 0 ? "+" + value.ToString("N0", Inv) : value.ToString("N0", Inv);

    /// <summary>例如“12月10日 – 12月16日 · 共 7 天”。</summary>
    public static string RangeSpan(RangeSelection range)
    {
        DateTime start = range.StartLocal;
        DateTime end = range.EndLocalExclusive.AddTicks(-1);
        if (range.IsSingleDay) return $"{start.Month}月{start.Day}日 {Weekdays[(int)start.DayOfWeek]}";
        bool thisYear = start.Year == DateTime.Today.Year && end.Year == DateTime.Today.Year;
        string a = start.ToString(thisYear ? "M月d日" : "yyyy年M月d日", Inv);
        string b = end.ToString(thisYear ? "M月d日" : "yyyy年M月d日", Inv);
        return $"{a} – {b} · 共 {range.Days} 天";
    }

    public static string EventTime(DateTime time) => time.ToString("HH:mm:ss", Inv);

    public static string EventDate(DateTime time) => time.ToString("MM-dd", Inv);
}
