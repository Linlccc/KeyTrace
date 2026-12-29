namespace KeyTrace.Services;

public enum RecordingStatus
{
    Starting,
    Running,
    Paused,
    NoPermission,
    Error,
}

public readonly record struct TodayCounters(long Keys, long Clicks, long WheelSteps, double DistancePx);

/// <summary>实时记录状态（线程安全）：运行状态、暂停、今日实时计数、当前按下的按键。</summary>
public sealed class LiveInputState
{
    readonly Lock _dayGate = new();
    readonly Lock _distanceGate = new();
    readonly Lock _heldGate = new();
    readonly HashSet<KeyCode> _heldKeys = [];
    readonly HashSet<MouseButton> _heldButtons = [];
    long _todayKeys;
    long _todayClicks;
    long _todayWheelSteps;
    double _todayDistancePx;
    DateOnly _day = DateOnly.FromDateTime(DateTime.Now);
    volatile bool _paused;
    volatile RecordingStatus _status = RecordingStatus.Starting;
    volatile string? _message;
    Action<Action>? _dispatch;
    long _pointerPacked;
    volatile bool _hasPointer;

    /// <summary>状态变化（运行 / 暂停 / 错误），经调度器投递。</summary>
    public event Action? StatusChanged;

    /// <summary>实时按键按下 / 释放。</summary>
    public event Action<KeyCode, bool>? KeyStateChanged;

    /// <summary>实时鼠标按键按下 / 释放。</summary>
    public event Action<MouseButton, bool>? MouseButtonChanged;

    /// <summary>实时垂直滚轮滚动（正值为向上，负值为向下）。</summary>
    public event Action<int>? WheelScrolled;

    public void SetDispatcher(Action<Action>? dispatch) => _dispatch = dispatch;

    public RecordingStatus Status => _status;

    public string? StatusMessage => _message;

    public bool IsPaused => _paused;

    /// <summary>当前是否可以切换暂停（只有钩子正常工作时才有意义）。</summary>
    public bool CanTogglePause => _status is RecordingStatus.Running or RecordingStatus.Paused;

    public string StatusTitle => _status switch
    {
        RecordingStatus.Starting => "正在启动",
        RecordingStatus.Running => "记录中",
        RecordingStatus.Paused => "已暂停",
        RecordingStatus.NoPermission => "缺少权限",
        RecordingStatus.Error => "记录异常",
        _ => "",
    };

    public string StatusDetail => _status switch
    {
        RecordingStatus.Running => "正在后台记录键鼠活动",
        RecordingStatus.Paused => _message ?? "已暂停记录，数据不会更新",
        RecordingStatus.NoPermission => _message ?? "需要在系统设置中授予辅助功能权限",
        RecordingStatus.Error => _message ?? "全局钩子启动失败",
        _ => "正在初始化全局输入监听",
    };

    public void SetStatus(RecordingStatus status, string? message = null)
    {
        if (_status == status && string.Equals(_message, message, StringComparison.Ordinal)) return;
        _status = status;
        _message = message;
        Raise(() => StatusChanged?.Invoke());
    }

    /// <summary>设置暂停状态；<paramref name="reason"/> 为暂停原因（例如锁屏 / 睡眠），null 表示用户手动暂停。</summary>
    public void SetPaused(bool paused, string? reason = null)
    {
        string? message = paused ? reason : null;
        if (_paused == paused && string.Equals(_message, message, StringComparison.Ordinal)) return;
        _paused = paused;
        _message = message;
        if (paused && _status == RecordingStatus.Running) _status = RecordingStatus.Paused;
        else if (!paused && _status == RecordingStatus.Paused) _status = RecordingStatus.Running;
        Raise(() => StatusChanged?.Invoke());
    }

    /// <summary>全局钩子正常运行（或带原因暂停）时同步状态，不清除已暂停标记。</summary>
    public void SetRunning(bool paused, string? pauseReason)
    {
        RecordingStatus next = paused ? RecordingStatus.Paused : RecordingStatus.Running;
        string? message = paused ? pauseReason : null;
        if (_status == next && _paused == paused && string.Equals(_message, message, StringComparison.Ordinal)) return;
        _status = next;
        _paused = paused;
        _message = message;
        Raise(() => StatusChanged?.Invoke());
    }

    public void NotifyKeyState(KeyCode key, bool pressed)
    {
        lock (_heldGate)
        {
            if (pressed) _heldKeys.Add(key);
            else _heldKeys.Remove(key);
        }
        Raise(() => KeyStateChanged?.Invoke(key, pressed));
    }

    public void NotifyMouseButton(MouseButton button, bool pressed)
    {
        lock (_heldGate)
        {
            if (pressed) _heldButtons.Add(button);
            else _heldButtons.Remove(button);
        }
        Raise(() => MouseButtonChanged?.Invoke(button, pressed));
    }

    public void NotifyWheel(int steps)
    {
        if (steps == 0) return;
        Raise(() => WheelScrolled?.Invoke(steps));
    }

    /// <summary>当前按住的按键快照（供页面挂载时同步初始状态）。</summary>
    public KeyCode[] HeldKeys()
    {
        lock (_heldGate) return [.. _heldKeys];
    }

    /// <summary>当前按住的鼠标按键快照。</summary>
    public MouseButton[] HeldButtons()
    {
        lock (_heldGate) return [.. _heldButtons];
    }

    /// <summary>记录全局指针最新位置（原始坐标：Windows / Linux 为物理像素，macOS 为全局点），仅用于实时界面展示，不参与持久化。</summary>
    public void UpdatePointer(int x, int y)
    {
        Interlocked.Exchange(ref _pointerPacked, ((long)x << 32) | (uint)y);
        _hasPointer = true;
    }

    /// <summary>读取最近一次记录的指针原始坐标；尚未收到指针事件时返回 false。</summary>
    public bool TryGetPointer(out int x, out int y)
    {
        if (_hasPointer)
        {
            long packed = Interlocked.Read(ref _pointerPacked);
            x = (int)(packed >> 32);
            y = (int)(uint)packed;
            return true;
        }
        x = 0;
        y = 0;
        return false;
    }

    public TodayCounters Snapshot()
    {
        RollDay();
        double distance;
        lock (_distanceGate) distance = _todayDistancePx;
        return new TodayCounters(
            Math.Max(0, Interlocked.Read(ref _todayKeys)),
            Math.Max(0, Interlocked.Read(ref _todayClicks)),
            Math.Max(0, Interlocked.Read(ref _todayWheelSteps)),
            distance);
    }

    public void SeedToday(long keys, long clicks, long wheelSteps, double distancePx)
    {
        RollDay();
        Interlocked.Exchange(ref _todayKeys, keys);
        Interlocked.Exchange(ref _todayClicks, clicks);
        Interlocked.Exchange(ref _todayWheelSteps, wheelSteps);
        lock (_distanceGate) _todayDistancePx = distancePx;
    }

    /// <summary>用数据库累计值替换计数中已落盘的部分（<paramref name="counted"/>），保留其后新产生的计数。</summary>
    public void AdjustToday(TodayCounters counted, TodayCounters stored)
    {
        RollDay();
        Interlocked.Add(ref _todayKeys, stored.Keys - counted.Keys);
        Interlocked.Add(ref _todayClicks, stored.Clicks - counted.Clicks);
        Interlocked.Add(ref _todayWheelSteps, stored.WheelSteps - counted.WheelSteps);
        lock (_distanceGate) _todayDistancePx = Math.Max(0, _todayDistancePx + stored.DistancePx - counted.DistancePx);
    }

    public void RecordKeyPress()
    {
        RollDay();
        Interlocked.Increment(ref _todayKeys);
    }

    public void RecordMouseClick()
    {
        RollDay();
        Interlocked.Increment(ref _todayClicks);
    }

    /// <summary>记录垂直滚轮格数（方向无关，按绝对值累加）。</summary>
    public void RecordWheel(int steps)
    {
        if (steps == 0) return;
        RollDay();
        Interlocked.Add(ref _todayWheelSteps, Math.Abs(steps));
    }

    public void RecordMove(double pixels)
    {
        if (pixels <= 0) return;
        RollDay();
        lock (_distanceGate) _todayDistancePx += pixels;
    }

    void RollDay()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        if (_day == today) return;
        lock (_dayGate)
        {
            if (_day == today) return;
            _day = today;
            Interlocked.Exchange(ref _todayKeys, 0);
            Interlocked.Exchange(ref _todayClicks, 0);
            Interlocked.Exchange(ref _todayWheelSteps, 0);
            lock (_distanceGate) _todayDistancePx = 0;
        }
    }

    void Raise(Action action)
    {
        Action<Action>? dispatch = _dispatch;
        if (dispatch is null) action();
        else dispatch(action);
    }
}
