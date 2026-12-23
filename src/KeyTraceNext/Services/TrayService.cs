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

/// <summary>系统托盘图标与菜单：展示实时状态、今日统计与常用操作。</summary>
public sealed class TrayService : IDisposable
{
    readonly TrayIcon _icon;
    readonly NativeMenu _menu = new();
    readonly NativeMenuItem _statusItem;
    readonly NativeMenuItem _todayItem;
    readonly NativeMenuItem _pauseItem;
    readonly LiveInputState _live;
    readonly TrayCallbacks _callbacks;
    readonly Bitmap _iconActive;
    readonly Bitmap _iconPaused;
    readonly Bitmap _iconWarning;
    readonly Action _statusHandler;
    Timer? _timer;
    int _refreshing;
    AppIconState _appliedState = (AppIconState)(-1);
    string? _lastTooltip;
    string? _lastStatusText;
    string? _lastTodayText;
    bool? _lastPaused;

    TrayService(TrayIcon icon, LiveInputState live, TrayCallbacks callbacks)
    {
        _icon = icon;
        _live = live;
        _callbacks = callbacks;

        _iconActive = AppIconFactory.CreateTrayIcon(AppIconState.Active);
        _iconPaused = AppIconFactory.CreateTrayIcon(AppIconState.Paused);
        _iconWarning = AppIconFactory.CreateTrayIcon(AppIconState.Warning);

        _statusItem = new NativeMenuItem { IsEnabled = false, Text = "状态：正在启动" };
        _todayItem = new NativeMenuItem { IsEnabled = false, Text = "今日：—" };
        _pauseItem = new NativeMenuItem("暂停记录", () => _callbacks.TogglePause()) { IsChecked = false };

        _menu.Items.Add(new NativeMenuItem("打开主面板", () => _callbacks.Open()));
        _menu.Items.Add(NativeMenuItem.Separator());
        _menu.Items.Add(_statusItem);
        _menu.Items.Add(_todayItem);
        _menu.Items.Add(NativeMenuItem.Separator());
        _menu.Items.Add(_pauseItem);
        _menu.Items.Add(new NativeMenuItem("设置…", () => _callbacks.OpenSettings()));
        _menu.Items.Add(NativeMenuItem.Separator());
        _menu.Items.Add(new NativeMenuItem("打开数据目录", () => _callbacks.OpenDataDir()));
        _menu.Items.Add(new NativeMenuItem("退出 KeyTraceNext", () => _callbacks.Exit()));

        _icon.ClickBehavior = TrayIconClickBehavior.ClickOpensActionRightClickOpensMenu;
        _icon.Menu = _menu;
        _icon.Icon = _iconActive;
        _icon.ToolTip = "KeyTraceNext · 正在启动";
        _icon.Clicked += OnIconClicked;
        _icon.IsVisible = true;

        _statusHandler = () => _ = RefreshAsync();
        _live.StatusChanged += _statusHandler;
        _timer = new Timer(_ => _ = RefreshAsync(), null, 0, 3000);
    }

    public static TrayService? TryCreate(PlatformBackend platform, LiveInputState live, TrayCallbacks callbacks)
    {
        TrayIconProvider? provider = platform.GetService<TrayIconProvider>();
        if (provider is null) return null;
        try
        {
            return new TrayService(provider.Create(), live, callbacks);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Tray icon is unavailable: " + ex.Message);
            return null;
        }
    }

    void OnIconClicked()
    {
        try
        {
            _callbacks.Open();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Tray open failed: " + ex.Message);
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
            bool paused = _live.IsPaused;
            _callbacks.Post(() => Apply(status, paused, today));
        }
        finally
        {
            Interlocked.Exchange(ref _refreshing, 0);
        }
    }

    void Apply(RecordingStatus status, bool paused, TodayCounters today)
    {
        AppIconState state = status switch
        {
            RecordingStatus.Paused => AppIconState.Paused,
            RecordingStatus.NoPermission or RecordingStatus.Error => AppIconState.Warning,
            _ => AppIconState.Active,
        };
        if (state != _appliedState)
        {
            _appliedState = state;
            _icon.Icon = state switch
            {
                AppIconState.Paused => _iconPaused,
                AppIconState.Warning => _iconWarning,
                _ => _iconActive,
            };
        }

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

        string statusText = $"状态：{statusTitle}";
        string todayText = $"今日：{today.Keys:N0} 键 · {today.Clicks:N0} 击 · 滚轮 {today.WheelSteps:N0} 格";
        bool changed = false;
        if (!string.Equals(statusText, _lastStatusText, StringComparison.Ordinal))
        {
            _lastStatusText = statusText;
            _statusItem.Text = statusText;
            changed = true;
        }
        if (!string.Equals(todayText, _lastTodayText, StringComparison.Ordinal))
        {
            _lastTodayText = todayText;
            _todayItem.Text = todayText;
            changed = true;
        }
        if (_lastPaused != paused)
        {
            _lastPaused = paused;
            _pauseItem.IsChecked = paused;
            changed = true;
        }
        if (changed) _menu.NotifyChanged();
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
        _live.StatusChanged -= _statusHandler;
        _icon.Clicked -= OnIconClicked;
        _icon.Menu = null;
        _icon.IsVisible = false;
        _icon.Dispose();
        _iconActive.Dispose();
        _iconPaused.Dispose();
        _iconWarning.Dispose();
    }
}
