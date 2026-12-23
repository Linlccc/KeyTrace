using System.Runtime.InteropServices;
using AwAUI.Graphics;
using AwAUI.Platform;
using KeyTraceNext.Native;

namespace KeyTraceNext.Services;

public sealed record TrayCallbacks(
    Func<Task<TodayCounters>> TodayTotals,
    Action<Action> Post,
    Action Open,
    Action OpenSettings,
    Action TogglePause,
    Action OpenDataDir,
    Action Exit);

/// <summary>系统托盘图标与自绘菜单：图标随记录状态变色，左键唤出 Aurora Glass 菜单，双击打开主面板。</summary>
public sealed class TrayService : IDisposable
{
    const int FallbackDoubleClickMs = 500;

    [DllImport("user32.dll")]
    static extern uint GetDoubleClickTime();

    readonly TrayIcon _icon;
    readonly TrayMenuHost _menu;
    readonly LiveInputState _live;
    readonly TrayCallbacks _callbacks;
    readonly Bitmap _iconActive;
    readonly Bitmap _iconPaused;
    readonly Bitmap _iconWarning;
    readonly Action _statusHandler;
    readonly long _doubleClickTime;
    Timer? _timer;
    int _refreshing;
    AppIconState _appliedState = (AppIconState)(-1);
    string? _lastTooltip;
    long? _lastDoubleClickAt;
    int _clickGeneration;
    bool _disposed;

    TrayService(TrayIcon icon, PlatformBackend platform, LiveInputState live, TrayCallbacks callbacks, bool preferTransparent)
    {
        _icon = icon;
        _live = live;
        _callbacks = callbacks;
        _doubleClickTime = ResolveDoubleClickTime();
        _menu = new TrayMenuHost(callbacks, platform, preferTransparent);

        _iconActive = AppIconFactory.CreateTrayIcon(AppIconState.Active);
        _iconPaused = AppIconFactory.CreateTrayIcon(AppIconState.Paused);
        _iconWarning = AppIconFactory.CreateTrayIcon(AppIconState.Warning);
        _appliedState = AppIconState.Active;

        _icon.ToolTip = "KeyTraceNext · 正在启动";
        _lastTooltip = "KeyTraceNext · 正在启动";
        _icon.Icon = _iconActive;
        _icon.Clicked += OnIconClicked;
        _icon.DoubleClicked += OnIconDoubleClicked;
        _icon.IsVisible = true;

        _statusHandler = () => _ = RefreshAsync();
        _live.StatusChanged += _statusHandler;
        _timer = new Timer(_ => _ = RefreshAsync(), null, 0, 3000);
    }

    public static TrayService? TryCreate(PlatformBackend platform, LiveInputState live, TrayCallbacks callbacks, bool preferTransparent = true)
    {
        TrayIconProvider? provider = platform.GetService<TrayIconProvider>();
        if (provider is null) return null;
        try
        {
            return new TrayService(provider.Create(), platform, live, callbacks, preferTransparent);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Tray icon is unavailable: " + ex.Message);
            return null;
        }
    }

    static long ResolveDoubleClickTime()
    {
        if (!OperatingSystem.IsWindows()) return FallbackDoubleClickMs;
        try
        {
            uint ms = GetDoubleClickTime();
            return ms is >= 100 and <= 5000 ? ms : FallbackDoubleClickMs;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return FallbackDoubleClickMs;
        }
    }

    void OnIconClicked()
    {
        if (_disposed) return;
        // 双击序列以尾随的抬起消息结束时，不再把刚被双击关闭的菜单重新打开
        if (_lastDoubleClickAt is { } doubleClickedAt && Environment.TickCount64 - doubleClickedAt <= _doubleClickTime) return;
        // 菜单刚因点击托盘图标或其他位置而关闭：这次点击用于收起菜单，不再延迟重开
        if (_menu.WasRecentlyDismissed) return;
        // 延迟到双击判定窗口结束后再切换菜单，避免首次点击弹出的菜单干扰双击
        int generation = ++_clickGeneration;
        _ = ToggleMenuAfterDelayAsync(generation);
    }

    async Task ToggleMenuAfterDelayAsync(int generation)
    {
        await Task.Delay((int)_doubleClickTime).ConfigureAwait(false);
        _callbacks.Post(() =>
        {
            if (_disposed || generation != _clickGeneration) return;
            try
            {
                _menu.Toggle();
            }
            catch (Exception ex)
            {
                AppLog.Warn("Tray menu failed: " + ex.Message);
            }
        });
    }

    void OnIconDoubleClicked()
    {
        if (_disposed) return;
        _clickGeneration++;
        _lastDoubleClickAt = Environment.TickCount64;
        _menu.Close();
        try
        {
            _callbacks.Open();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Tray open failed: " + ex.Message);
        }
    }

    void ApplyIcon(AppIconState state)
    {
        if (_appliedState == state) return;
        _appliedState = state;
        _icon.Icon = state switch
        {
            AppIconState.Paused => _iconPaused,
            AppIconState.Warning => _iconWarning,
            _ => _iconActive,
        };
    }

    async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _refreshing, 1) == 1) return;
        try
        {
            TodayCounters today;
            try
            {
                today = await _callbacks.TodayTotals().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                AppLog.Warn("Tray totals query failed: " + ex.Message);
                today = default;
            }

            RecordingStatus status = _live.Status;
            _callbacks.Post(() => Apply(status, today));
        }
        finally
        {
            Interlocked.Exchange(ref _refreshing, 0);
        }
    }

    void Apply(RecordingStatus status, TodayCounters today)
    {
        if (_disposed) return;
        AppIconState state = status switch
        {
            RecordingStatus.Paused => AppIconState.Paused,
            RecordingStatus.NoPermission or RecordingStatus.Error => AppIconState.Warning,
            _ => AppIconState.Active,
        };
        ApplyIcon(state);

        string statusTitle = status switch
        {
            RecordingStatus.Starting => "正在启动",
            RecordingStatus.Running => "记录中",
            RecordingStatus.Paused => "已暂停",
            RecordingStatus.NoPermission => "缺少权限",
            RecordingStatus.Error => "记录异常",
            _ => "",
        };

        string tooltip = $"KeyTraceNext · {statusTitle} · 今日 {today.Keys:N0} 键 / {today.Clicks:N0} 击";
        if (!string.Equals(tooltip, _lastTooltip, StringComparison.Ordinal))
        {
            _lastTooltip = tooltip;
            _icon.ToolTip = tooltip;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer?.Dispose();
        _timer = null;
        _live.StatusChanged -= _statusHandler;
        _icon.Clicked -= OnIconClicked;
        _icon.DoubleClicked -= OnIconDoubleClicked;
        _menu.Dispose();
        _icon.IsVisible = false;
        _icon.Dispose();
        _iconActive.Dispose();
        _iconPaused.Dispose();
        _iconWarning.Dispose();
    }
}
