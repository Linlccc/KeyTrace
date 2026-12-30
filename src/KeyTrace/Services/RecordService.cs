using System.Collections.Concurrent;
using System.Reactive.Linq;
using KeyTrace.Native;
using SharpHook;
using SharpHook.Providers;
using SharpHook.Reactive;

namespace KeyTrace.Services;

/// <summary>全局键鼠记录服务：订阅 SharpHook 全局钩子，聚合后定期写入存储。</summary>
public sealed class RecordService : IDisposable
{
    const int WatchdogIntervalMs = 2000;
    const int StableRunMs = 30000;
    const double MaxMoveStepPx = 12000;

    /// <summary>数据库持续不可写时，内存中最多保留的待写入事件数。</summary>
    const int MaxPendingEvents = 200_000;

    static readonly TimeSpan s_shutdownFlushTimeout = TimeSpan.FromSeconds(10);

    readonly StorageService _storage;
    readonly LiveInputState _live;
    readonly AppPreferences _prefs;
    readonly ReactiveGlobalHook _hook = new();
    readonly List<IDisposable> _subscriptions = [];
    readonly ConcurrentQueue<KeyEventRecord> _keyQueue = new();
    readonly ConcurrentQueue<MouseEventRecord> _mouseQueue = new();
    readonly Lock _moveGate = new();
    readonly Lock _inputGate = new();
    readonly Lock _pauseGate = new();
    readonly Lock _hookGate = new();
    readonly SemaphoreSlim _flushGate = new(1, 1);
    readonly WheelStepCounter _verticalWheel = new();
    readonly WheelStepCounter _horizontalWheel = new();
    readonly WheelBurst _wheelBurst = new();
    readonly Dictionary<long, (double Distance, int Samples)> _movement = [];
    readonly HashSet<KeyCode> _pressedKeys = [];
    readonly HashSet<MouseButton> _pressedButtons = [];
    Timer? _saveTimer;
    Timer? _watchdog;
    Task? _hookTask;
    int _lastX;
    int _lastY;
    bool _hasLastPos;
    bool _wasExcluded;
    volatile bool _started;
    volatile bool _disposed;
    volatile bool _paused;
    volatile bool _keyboardEnabled = true;
    volatile bool _mouseEnabled = true;
    volatile string[] _excluded = [];
    bool _userPaused;
    bool _locked;
    bool _suspended;
    long _hookStartedAt;
    long _restartAt;
    int _restartAttempts;

    public RecordService(StorageService storage, LiveInputState live, AppPreferences prefs)
    {
        _storage = storage;
        _live = live;
        _prefs = prefs;
        SyncPreferences();
        _prefs.Changed += SyncPreferences;
    }

    public void Start()
    {
        if (_started || _disposed) return;
        _started = true;

        _subscriptions.Add(_hook.KeyPressed.Subscribe(OnKeyPressed));
        _subscriptions.Add(_hook.KeyReleased.Subscribe(OnKeyReleased));
        _subscriptions.Add(_hook.MousePressed.Subscribe(OnMousePressed));
        _subscriptions.Add(_hook.MouseReleased.Subscribe(OnMouseReleased));
        _subscriptions.Add(_hook.MouseWheel.Subscribe(OnMouseWheel));
        _subscriptions.Add(_hook.MouseMoved.Subscribe(OnPointerMoved));
        _subscriptions.Add(_hook.MouseDragged.Subscribe(OnPointerMoved));
        // Wayland 下普通鼠标没有绝对坐标，libuiohook 会改用相对移动事件（Data.X/Y 为相对位移）
        _subscriptions.Add(_hook.MouseMovedRelative.Subscribe(OnPointerMovedRelative));
        _subscriptions.Add(_hook.MouseDraggedRelative.Subscribe(OnPointerMovedRelative));

        _saveTimer = new Timer(_ => _ = FlushAsync(), null, AppConstants.SaveIntervalMs, AppConstants.SaveIntervalMs);
        _watchdog = new Timer(_ => WatchdogTick(), null, WatchdogIntervalMs, WatchdogIntervalMs);
        TryStartHook();
    }

    /// <summary>权限刚授予或手动重新检测时立即尝试启动钩子，无需等待看门狗轮询。</summary>
    public void RecheckPermission()
    {
        if (_disposed || !_started || _hook.IsRunning) return;
        if (!PlatformPermission.HasHookPermission()) return;
        _restartAttempts = 0;
        _restartAt = 0;
        TryStartHook();
    }

    static string HookStartErrorText(Exception ex)
        => OperatingSystem.IsLinux()
            ? "全局输入监听启动失败：请确认当前用户可访问 /dev/input 与 /dev/uinput（加入 input 组并配置 udev 规则）或改用 X11 会话，正在自动重试。"
            : "全局输入监听启动失败，正在自动重启：" + ex.Message;

    static string HookStoppedErrorText()
        => OperatingSystem.IsLinux()
            ? "全局输入监听异常终止：请检查 /dev/input 与 /dev/uinput 访问权限（input 组 / udev 规则）或改用 X11 会话，正在自动重试。"
            : "全局输入监听异常终止，正在自动重启…";

    static void LogLinuxBackendHint()
    {
        if (!OperatingSystem.IsLinux()) return;
        try
        {
            UioHookProvider provider = UioHookProvider.Instance;
            AppLog.Warn($"Linux hook backend: requested={provider.GetLinuxMode()}, loaded={provider.GetLoadedLinuxBackend()}.");
        }
        catch (Exception ex)
        {
            AppLog.Warn("Reading Linux hook backend failed: " + ex.Message);
        }
    }

    bool WaitForPermission()
    {
        if (PlatformPermission.HasHookPermission()) return false;
        _restartAttempts = 0;
        _restartAt = 0;
        if (_live.Status != RecordingStatus.NoPermission)
        {
            AppLog.Warn("Global input hook is waiting for system permission.");
            _live.SetStatus(RecordingStatus.NoPermission, PlatformPermission.HookPermissionMessage);
        }
        return true;
    }

    void TryStartHook()
    {
        if (_disposed) return;
        lock (_hookGate)
        {
            if (_disposed || _hook.IsRunning) return;
            if (WaitForPermission()) return;
            try
            {
                _hookTask = _hook.RunAsync(GlobalHookType.All, useBackgroundThread: true);
                _hookStartedAt = Environment.TickCount64;
                _restartAt = 0;
                _live.SetRunning(_paused, PauseReason());
                _ = _hookTask.ContinueWith(OnHookCompleted, TaskScheduler.Default);
                AppLog.Info(_restartAttempts > 0 ? $"Global input hook restarted (attempt {_restartAttempts})." : "Global input hook started.");
            }
            catch (Exception ex)
            {
                if (WaitForPermission()) return;
                AppLog.Error("Failed to start global input hook", ex);
                LogLinuxBackendHint();
                _restartAttempts++;
                _restartAt = Environment.TickCount64 + NextBackoffMs();
                _live.SetStatus(RecordingStatus.Error, HookStartErrorText(ex));
            }
        }
    }

    long NextBackoffMs() => Math.Min(60, 1 << Math.Min(_restartAttempts, 6)) * 1000L;

    void OnHookCompleted(Task task)
    {
        if (_disposed) return;
        lock (_hookGate)
        {
            if (_disposed) return;
            if (WaitForPermission()) return;
            if (task.IsFaulted)
            {
                Exception ex = task.Exception?.GetBaseException() ?? new InvalidOperationException("Unknown hook error");
                AppLog.Error("Global input hook faulted", ex);
                LogLinuxBackendHint();
                _live.SetStatus(RecordingStatus.Error, HookStoppedErrorText());
            }
            else
            {
                AppLog.Warn("Global input hook stopped unexpectedly.");
                _live.SetStatus(RecordingStatus.Error, "全局输入监听已停止，正在自动重启…");
            }
            _restartAttempts++;
            _restartAt = Environment.TickCount64 + NextBackoffMs();
        }
    }

    /// <summary>看门狗：钩子意外退出后按退避间隔自动重启。</summary>
    void WatchdogTick()
    {
        if (_disposed || !_started) return;
        lock (_hookGate)
        {
            if (_disposed) return;
            if (_hook.IsRunning)
            {
                if (Environment.TickCount64 - _hookStartedAt > StableRunMs) _restartAttempts = 0;
                return;
            }
            if (Environment.TickCount64 < _restartAt) return;
            TryStartHook();
        }
    }

    void SyncPreferences()
    {
        bool keyboardOff = _keyboardEnabled && !_prefs.RecordKeyboard;
        bool mouseOff = _mouseEnabled && !_prefs.RecordMouse;
        _keyboardEnabled = _prefs.RecordKeyboard;
        _mouseEnabled = _prefs.RecordMouse;
        _excluded = [.. _prefs.ExcludedApps];
        // 关闭某一类设备时释放它已按下的状态，另一类设备不受影响
        if (keyboardOff || mouseOff) ReleaseInputs(keyboardOff, mouseOff);
    }

    // ---------- 暂停状态 ----------

    /// <summary>用户手动暂停 / 继续。</summary>
    public void SetPaused(bool paused)
    {
        lock (_pauseGate)
        {
            if (_userPaused == paused) return;
            _userPaused = paused;
        }
        UpdatePause();
    }

    /// <summary>屏幕锁定 / 会话断开时暂停记录。</summary>
    public void SetLocked(bool locked)
    {
        lock (_pauseGate)
        {
            if (_locked == locked) return;
            _locked = locked;
        }
        UpdatePause();
    }

    /// <summary>系统睡眠时暂停记录。</summary>
    public void SetSuspended(bool suspended)
    {
        lock (_pauseGate)
        {
            if (_suspended == suspended) return;
            _suspended = suspended;
        }
        UpdatePause();
    }

    string? PauseReason()
    {
        lock (_pauseGate)
        {
            if (_locked) return "屏幕已锁定，解锁后自动继续记录";
            if (_suspended) return "系统睡眠中，唤醒后自动继续记录";
            return null;
        }
    }

    void UpdatePause()
    {
        bool paused;
        lock (_pauseGate) paused = _userPaused || _locked || _suspended;
        if (_paused != paused)
        {
            _paused = paused;
            ReleaseInputs(keyboard: true, mouse: true);
        }
        if (_live.Status is RecordingStatus.Running or RecordingStatus.Paused) _live.SetRunning(paused, PauseReason());
    }

    /// <summary>清除“仍按住”的状态并通知界面，避免停止记录后按键一直显示为按下。</summary>
    void ReleaseInputs(bool keyboard, bool mouse)
    {
        lock (_inputGate)
        {
            if (keyboard)
            {
                foreach (KeyCode key in _pressedKeys) _live.NotifyKeyState(key, false);
                _pressedKeys.Clear();
            }
            if (mouse)
            {
                foreach (MouseButton button in _pressedButtons) _live.NotifyMouseButton(button, false);
                _pressedButtons.Clear();
                _hasLastPos = false;
                _verticalWheel.Reset();
                _horizontalWheel.Reset();
                Enqueue(_wheelBurst.Take());
            }
        }
    }

    /// <summary>前台应用命中“排除应用”名单时跳过记录；切换状态时清理按键状态。</summary>
    bool IsForegroundExcluded()
    {
        string[] excluded = _excluded;
        bool hit = excluded.Length > 0
            && ForegroundApp.GetForegroundProcessName() is { } name
            && excluded.Contains(name, StringComparer.OrdinalIgnoreCase);
        if (hit != _wasExcluded)
        {
            _wasExcluded = hit;
            ReleaseInputs(keyboard: true, mouse: true);
        }
        return hit;
    }

    bool CanRecordKeyboard()
    {
        if (_disposed || _paused || !_keyboardEnabled) return false;
        return !IsForegroundExcluded();
    }

    bool CanRecordMouse()
    {
        if (_disposed || _paused || !_mouseEnabled) return false;
        return !IsForegroundExcluded();
    }

    // ---------- 持久化 ----------

    /// <summary>把队列中的记录写入存储；上一次写入尚未完成时跳过。</summary>
    public async Task FlushAsync()
    {
        if (!await _flushGate.WaitAsync(0).ConfigureAwait(false)) return;
        try
        {
            await FlushCoreAsync(includeActiveWheel: false).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Error("Failed to persist input records", ex);
        }
        finally
        {
            _flushGate.Release();
        }
    }

    /// <summary>
    /// 先落盘待写入的记录，再执行会改变历史数据的操作（清空 / 恢复，可为 null），最后让今日实时计数与数据库重新对齐。
    /// 期间产生的新输入留在队列与实时计数中，不会丢失或重复。
    /// </summary>
    public async Task SynchronizeAsync(Func<Task>? operation = null)
    {
        await _flushGate.WaitAsync().ConfigureAwait(false);
        try
        {
            TodayCounters counted = _live.Snapshot();
            await FlushCoreAsync(includeActiveWheel: true).ConfigureAwait(false);
            if (operation is not null) await operation().ConfigureAwait(false);
            _live.AdjustToday(counted, await _storage.QueryTodayTotalsAsync().ConfigureAwait(false));
        }
        finally
        {
            _flushGate.Release();
        }
    }

    /// <param name="includeActiveWheel">是否连同仍在进行的滚动一起写入；定时写入时留到滚动结束，避免把一次滚动拆成两条。</param>
    async Task FlushCoreAsync(bool includeActiveWheel)
    {
        lock (_inputGate)
            Enqueue(includeActiveWheel ? _wheelBurst.Take() : _wheelBurst.TakeIfIdle(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        List<KeyEventRecord> keys = Drain(_keyQueue);
        List<MouseEventRecord> mouse = Drain(_mouseQueue);
        List<MovementBucket> movement = DrainMovement();
        try
        {
            await _storage.SaveBatchAsync(keys, mouse, movement).ConfigureAwait(false);
        }
        catch
        {
            // 写入在单个事务中完成，失败即全部回滚；放回队列等待下次重试
            if (_keyQueue.Count + _mouseQueue.Count + keys.Count + mouse.Count <= MaxPendingEvents)
            {
                keys.ForEach(_keyQueue.Enqueue);
                mouse.ForEach(_mouseQueue.Enqueue);
            }
            foreach (MovementBucket bucket in movement) AddMovement(bucket.MinuteUtcMs, bucket.DistancePx, bucket.Samples);
            throw;
        }
    }

    static List<T> Drain<T>(ConcurrentQueue<T> queue)
    {
        List<T> list = new(queue.Count);
        while (queue.TryDequeue(out T? item)) list.Add(item);
        return list;
    }

    List<MovementBucket> DrainMovement()
    {
        lock (_moveGate)
        {
            if (_movement.Count == 0) return [];
            List<MovementBucket> list = [.. _movement.Select(kv => new MovementBucket(kv.Key, kv.Value.Distance, kv.Value.Samples))];
            _movement.Clear();
            return list;
        }
    }

    void AddMovement(long minute, double distance, int samples)
    {
        lock (_moveGate)
        {
            (double Distance, int Samples) acc = _movement.GetValueOrDefault(minute);
            _movement[minute] = (acc.Distance + distance, acc.Samples + samples);
        }
    }

    #region 事件处理

    void OnKeyPressed(KeyboardHookEventArgs e)
    {
        if (!CanRecordKeyboard()) return;
        KeyCode key = e.Data.KeyCode;
        if (key == KeyCode.VcUndefined) return;
        bool isRepeat;
        lock (_inputGate)
        {
            isRepeat = !_pressedKeys.Add(key);
            // 新的按下动作会结束当前滚动，保持事件流的先后顺序
            if (!isRepeat) Enqueue(_wheelBurst.Take());
        }
        _live.NotifyKeyState(key, true);
        if (isRepeat) return;
        _live.RecordKeyPress();
        _keyQueue.Enqueue(new KeyEventRecord(e.EventTime.ToUnixTimeMilliseconds(), RecordType.Pressed, key, (int)e.RawEvent.Mask));
    }

    void OnKeyReleased(KeyboardHookEventArgs e)
    {
        if (!CanRecordKeyboard()) return;
        KeyCode key = e.Data.KeyCode;
        if (key == KeyCode.VcUndefined) return;
        lock (_inputGate) _pressedKeys.Remove(key);
        _live.NotifyKeyState(key, false);
        _keyQueue.Enqueue(new KeyEventRecord(e.EventTime.ToUnixTimeMilliseconds(), RecordType.Released, key, (int)e.RawEvent.Mask));
    }

    void OnMousePressed(MouseHookEventArgs e)
    {
        if (!CanRecordMouse()) return;
        MouseButton button = e.Data.Button;
        if (button == MouseButton.NoButton) return;
        bool isNew;
        lock (_inputGate)
        {
            isNew = _pressedButtons.Add(button);
            if (isNew) Enqueue(_wheelBurst.Take());
        }
        if (!isNew) return;
        _live.NotifyMouseButton(button, true);
        _live.RecordMouseClick();
        _mouseQueue.Enqueue(new MouseEventRecord(e.EventTime.ToUnixTimeMilliseconds(), RecordType.Pressed, button, e.Data.X, e.Data.Y, 0));
    }

    void OnMouseReleased(MouseHookEventArgs e)
    {
        if (!CanRecordMouse()) return;
        MouseButton button = e.Data.Button;
        if (button == MouseButton.NoButton) return;
        lock (_inputGate) _pressedButtons.Remove(button);
        _live.NotifyMouseButton(button, false);
        _mouseQueue.Enqueue(new MouseEventRecord(e.EventTime.ToUnixTimeMilliseconds(), RecordType.Released, button, e.Data.X, e.Data.Y, 0));
    }

    void OnMouseWheel(MouseWheelHookEventArgs e)
    {
        if (!CanRecordMouse()) return;
        bool vertical = e.Data.Direction == MouseWheelScrollDirection.Vertical;
        int steps;
        lock (_inputGate) steps = (vertical ? _verticalWheel : _horizontalWheel).Add(WheelStepCounter.ToSteps(e.Data));
        RecordWheelSteps(vertical, steps, e.Data.X, e.Data.Y, e.EventTime.ToUnixTimeMilliseconds());
    }

    internal void RecordWheelSteps(bool vertical, int steps, int x, int y, long timeMs)
    {
        if (steps == 0) return;
        if (vertical)
        {
            _live.RecordWheel(steps);
            _live.NotifyWheel(steps);
        }
        else
        {
            // SharpHook 约定横向滚动正值向左、负值向右；存储侧统一为正值表示向右
            steps = -steps;
        }
        MouseEventRecord record = new(timeMs, vertical ? RecordType.Wheel : RecordType.HorizontalWheel, MouseButton.NoButton, x, y, steps);
        lock (_inputGate) Enqueue(_wheelBurst.Add(record));
    }

    void Enqueue(MouseEventRecord? record)
    {
        if (record is { } value) _mouseQueue.Enqueue(value);
    }

    /// <summary>把一次指针位移换算为可记录的像素距离；零位移或异常跳变返回 0。</summary>
    internal static double MoveDistance(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return 0;
        double distance = Math.Sqrt((double)dx * dx + (double)dy * dy);
        return distance > MaxMoveStepPx ? 0 : distance;
    }

    void RecordMoveDistance(double distance, long timeMs)
    {
        if (distance <= 0) return;
        AddMovement(TimeUtil.MinuteOf(timeMs), distance, 1);
        _live.RecordMove(distance);
    }

    void OnPointerMoved(MouseHookEventArgs e)
    {
        int x = e.Data.X;
        int y = e.Data.Y;
        // 指针位置供「屏幕与指针」板块实时展示；暂停记录时也保持更新
        _live.UpdatePointer(x, y);
        if (!CanRecordMouse()) return;
        int dx;
        int dy;
        lock (_inputGate)
        {
            if (!_hasLastPos)
            {
                _lastX = x;
                _lastY = y;
                _hasLastPos = true;
                return;
            }
            dx = x - _lastX;
            dy = y - _lastY;
            _lastX = x;
            _lastY = y;
        }
        RecordMoveDistance(MoveDistance(dx, dy), e.EventTime.ToUnixTimeMilliseconds());
    }

    /// <summary>Wayland 相对移动事件：Data.X/Y 即本次位移的 dx/dy，不依赖绝对坐标。</summary>
    void OnPointerMovedRelative(MouseHookEventArgs e)
    {
        if (!CanRecordMouse()) return;
        RecordMoveDistance(MoveDistance(e.Data.X, e.Data.Y), e.EventTime.ToUnixTimeMilliseconds());
    }

    #endregion

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _prefs.Changed -= SyncPreferences;

        _saveTimer?.Dispose();
        _watchdog?.Dispose();

        try
        {
            if (_hook.IsRunning) _hook.Stop();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Stopping global hook failed: " + ex.Message);
        }

        foreach (IDisposable subscription in _subscriptions) subscription.Dispose();
        _subscriptions.Clear();

        // 等待正在进行的写入结束，再写入最后一批，避免退出时丢失数据
        bool entered = _flushGate.Wait(s_shutdownFlushTimeout);
        try
        {
            FlushCoreAsync(includeActiveWheel: true).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            AppLog.Error("Final flush failed", ex);
        }
        finally
        {
            if (entered) _flushGate.Release();
        }

        _hook.Dispose();
    }
}
