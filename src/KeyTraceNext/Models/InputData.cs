namespace KeyTraceNext.Models;

/// <summary>输入事件类型。</summary>
public enum RecordType
{
    Pressed = 0,
    Released = 1,
    Wheel = 2,
    HorizontalWheel = 3,
}

/// <summary>键盘事件（时间使用 Unix 毫秒 UTC）。</summary>
public readonly record struct KeyEventRecord(long TimeUtcMs, RecordType Type, KeyCode KeyCode, int Mask);

/// <summary>鼠标事件（时间使用 Unix 毫秒 UTC；滚轮事件使用 <see cref="Delta"/>，其值为滚动格数，正数表示向上）。</summary>
public readonly record struct MouseEventRecord(long TimeUtcMs, RecordType Type, MouseButton Button, int X, int Y, int Delta);

/// <summary>一分钟内的鼠标移动聚合。</summary>
public readonly record struct MovementBucket(long MinuteUtcMs, double DistancePx, int Samples);

/// <summary>本地时间与 Unix 毫秒互转。</summary>
public static class TimeUtil
{
    public static long ToUnixMs(DateTime local)
    {
        DateTime l = local.Kind == DateTimeKind.Utc
            ? local.ToLocalTime()
            : DateTime.SpecifyKind(local, DateTimeKind.Local);
        return new DateTimeOffset(l).ToUnixTimeMilliseconds();
    }

    public static DateTime FromUnixMs(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;
}
