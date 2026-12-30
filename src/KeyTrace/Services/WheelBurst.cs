namespace KeyTrace.Services;

/// <summary>
/// 把一次连续滚动合并为一条记录：方向相同、间隔不超过 <see cref="GapMs"/> 的滚动累加格数。
/// 汇总按分钟统计，因此跨分钟时另起一条，保证每分钟的格数准确。
/// </summary>
internal sealed class WheelBurst
{
    /// <summary>停手超过该时长视为一次滚动结束。</summary>
    public const int GapMs = 1000;

    MouseEventRecord? _pending;
    long _lastMs;

    /// <summary>并入一次滚动；无法与上一次合并时返回已结束的那条记录。</summary>
    public MouseEventRecord? Add(MouseEventRecord record)
    {
        MouseEventRecord? finished = null;
        if (_pending is { } pending && CanMerge(pending, record))
        {
            // 时间保留滚动开始时刻，坐标取最后位置
            _pending = record with { TimeUtcMs = pending.TimeUtcMs, Delta = pending.Delta + record.Delta };
        }
        else
        {
            finished = _pending;
            _pending = record;
        }
        _lastMs = record.TimeUtcMs;
        return finished;
    }

    /// <summary>取出滚动记录并结束合并；没有时返回 null。</summary>
    public MouseEventRecord? Take()
    {
        MouseEventRecord? finished = _pending;
        _pending = null;
        return finished;
    }

    /// <summary>仅当滚动已经停止时取出；系统时钟回拨时同样视为已停止。</summary>
    public MouseEventRecord? TakeIfIdle(long nowMs)
        => nowMs - _lastMs is >= 0 and <= GapMs ? null : Take();

    bool CanMerge(MouseEventRecord pending, MouseEventRecord record)
        => pending.Type == record.Type
            && Math.Sign(pending.Delta) == Math.Sign(record.Delta)
            && record.TimeUtcMs - _lastMs is >= 0 and <= GapMs
            && TimeUtil.MinuteOf(pending.TimeUtcMs) == TimeUtil.MinuteOf(record.TimeUtcMs);
}
