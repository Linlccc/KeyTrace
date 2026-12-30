namespace KeyTrace.Services;

public enum GameNoticeKind
{
    LevelUp,
    Quest,
    Achievement,
}

/// <summary>需要告诉用户的进展（升级、完成任务、解锁成就）。</summary>
public sealed record GameNotice(GameNoticeKind Kind, string Title, string Detail);

/// <summary>把历史合计与今日实时计数合成角色状态；除 <see cref="Attach"/> 外都在 UI 线程调用。</summary>
public sealed class GameProgress
{
    /// <summary>清空或恢复备份后，实时计数要稍后才与数据库对齐，这段时间内的变化不算新进展。</summary>
    static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(3);

    readonly HashSet<KeyCode> _usedKeys = [];
    IStatsSource? _source;
    LiveInputState? _live;
    Action<Action>? _post;
    CareerHistory? _history;
    DateOnly _historyDay;
    DateTime _quietUntil;
    int _loadVersion;
    bool _loading;

    /// <summary>当前状态；历史尚未加载完成时为 null。</summary>
    public PlayerState? State { get; private set; }

    public event Action? Changed;

    public event Action<GameNotice>? Noticed;

    public void Attach(IStatsSource source, LiveInputState live, Action<Action> post)
    {
        if (_source is not null) _source.HistoryChanged -= OnHistoryChanged;
        if (_live is not null) _live.KeyStateChanged -= OnKeyStateChanged;
        _source = source;
        _live = live;
        _post = post;
        Reset();
        source.HistoryChanged += OnHistoryChanged;
        live.KeyStateChanged += OnKeyStateChanged;
    }

    void Reset()
    {
        _loadVersion++;
        _loading = false;
        _history = null;
        _usedKeys.Clear();
        State = null;
    }

    void OnHistoryChanged() => _post?.Invoke(() =>
    {
        Reset();
        _quietUntil = DateTime.Now + SettleTime;
        Refresh();
    });

    void OnKeyStateChanged(KeyCode key, bool pressed)
    {
        if (pressed && _live is { Status: RecordingStatus.Running }) _usedKeys.Add(key);
    }

    /// <summary>按最新计数更新状态；首次调用或跨天后会先在后台加载历史。</summary>
    public void Refresh()
    {
        if (_live is null) return;
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        if (_history is not { } history || _historyDay != today)
        {
            if (!_loading) _ = LoadAsync(today);
            return;
        }
        TodayCounters counters = _live.Snapshot();
        PlayerState? before = State;
        if (before is not null && before.Today == counters && before.Date == today) return;
        PlayerState after = GameRules.Build(history, _usedKeys.Count, today, counters);
        State = after;
        Changed?.Invoke();
        if (before is not null && DateTime.Now >= _quietUntil) Announce(before, after);
    }

    async Task LoadAsync(DateOnly today)
    {
        _loading = true;
        int version = _loadVersion;
        CareerHistory? history = null;
        try
        {
            history = await _source!.QueryCareerAsync(today).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Loading career history failed: " + ex.Message);
        }
        _post?.Invoke(() =>
        {
            if (version != _loadVersion) return;
            _loading = false;
            if (history is null) return;
            _history = history;
            _historyDay = today;
            _usedKeys.UnionWith(history.UsedKeys);
            Refresh();
        });
    }

    void Announce(PlayerState before, PlayerState after)
    {
        if (after.Level > before.Level)
            Noticed?.Invoke(new GameNotice(GameNoticeKind.LevelUp, $"升级！Lv.{after.Level}",
                after.Title == before.Title ? "继续保持，下一级见" : $"获得新称号「{after.Title}」"));
        if (after.Date == before.Date)
        {
            for (int i = 0; i < after.Quests.Count; i++)
                if (after.Quests[i].Done && !before.Quests[i].Done)
                    Noticed?.Invoke(new GameNotice(GameNoticeKind.Quest, $"任务完成：{after.Quests[i].Quest.Name}", $"{after.Quests[i].Quest.Goal} · 经验 +{after.Quests[i].Quest.Reward}"));
        }
        for (int i = 0; i < after.Achievements.Count; i++)
            if (after.Achievements[i].Done && !before.Achievements[i].Done)
                Noticed?.Invoke(new GameNotice(GameNoticeKind.Achievement, $"解锁成就：{after.Achievements[i].Item.Name}", after.Achievements[i].Item.Desc));
    }
}
