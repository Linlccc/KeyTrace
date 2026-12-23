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

/// <summary>系统托盘图标与自绘菜单：图标随记录状态变色，左键打开主面板，右键弹出 Aurora Glass 风格菜单。</summary>
public sealed class TrayService : IDisposable
{
    readonly Win32TrayHost _icon;
    readonly TrayMenuHost _menu;
    readonly LiveInputState _live;
    readonly TrayCallbacks _callbacks;
    readonly int _iconSize;
    readonly Action _statusHandler;
    Timer? _timer;
    int _refreshing;
    AppIconState _appliedState = (AppIconState)(-1);
    string? _lastTooltip;
    bool _disposed;

    TrayService(PlatformBackend platform, Win32TrayHost icon, LiveInputState live, TrayCallbacks callbacks, bool preferTransparent)
    {
        _icon = icon;
        _live = live;
        _callbacks = callbacks;
        _iconSize = Win32TrayHost.RecommendedIconSize;
        _menu = new TrayMenuHost(callbacks, platform, preferTransparent);

        _icon.LeftClicked += OnIconClicked;
        _icon.MenuRequested += OnMenuRequested;
        _icon.SetToolTip("KeyTraceNext · 正在启动");
        _lastTooltip = "KeyTraceNext · 正在启动";
        ApplyIcon(AppIconState.Active);

        _statusHandler = () => _ = RefreshAsync();
        _live.StatusChanged += _statusHandler;
        _timer = new Timer(_ => _ = RefreshAsync(), null, 0, 3000);
    }

    public static TrayService? TryCreate(PlatformBackend platform, LiveInputState live, TrayCallbacks callbacks, bool preferTransparent = true)
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            return new TrayService(platform, new Win32TrayHost(), live, callbacks, preferTransparent);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Tray icon is unavailable: " + ex.Message);
            return null;
        }
    }

    void ApplyIcon(AppIconState state)
    {
        if (_appliedState == state) return;
        _appliedState = state;
        byte[] rgba = AppIconFactory.RenderTrayIconRgba(state, _iconSize);
        _icon.SetIcon(rgba, _iconSize);
    }

    void OnIconClicked()
    {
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

    void OnMenuRequested()
    {
        try
        {
            _menu.Toggle();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Tray menu failed: " + ex.Message);
        }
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
            _icon.SetToolTip(tooltip);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer?.Dispose();
        _timer = null;
        _live.StatusChanged -= _statusHandler;
        _icon.LeftClicked -= OnIconClicked;
        _icon.MenuRequested -= OnMenuRequested;
        _menu.Dispose();
        _icon.Dispose();
    }
}
