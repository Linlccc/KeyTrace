namespace KeyTrace.Services;

/// <summary>界面使用的统计数据源（真实存储、演示数据与空数据各有一个实现）。</summary>
public interface IStatsSource
{
    event Action? DataChanged;

    /// <summary>历史数据被整体替换（清空、恢复备份）。</summary>
    event Action? HistoryChanged;

    /// <summary>查询指定时间范围的统计快照；<paramref name="idleGapMinutes"/> 为判定空闲的连续无操作分钟数。</summary>
    Task<StatsSnapshot> QueryAsync(RangeSelection range, int idleGapMinutes = 5, CancellationToken ct = default);

    /// <summary>分页查询输入事件明细。</summary>
    Task<EventPage> QueryEventsAsync(EventQuery query, CancellationToken ct = default);

    /// <summary>查询 <paramref name="today"/> 之前每个活跃日的合计，以及用过的全部按键（用于等级与成就）。</summary>
    Task<CareerHistory> QueryCareerAsync(DateOnly today, CancellationToken ct = default);

    Task<StorageInfo> GetStorageInfoAsync(CancellationToken ct = default);

    Task ClearAllAsync(CancellationToken ct = default);
}
