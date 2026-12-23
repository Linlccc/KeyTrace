using System.Globalization;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

public sealed record NavItem(string Id, string Code, string Label, SvgDocument Icon);

public partial class MainView
{
    public static readonly IReadOnlyList<NavItem> NavItems =
    [
        new("dashboard", "01", "总览", AppIcons.Dashboard),
        new("live", "02", "实时", AppIcons.Activity),
        new("keyboard", "03", "键盘", AppIcons.Keyboard),
        new("mouse", "04", "鼠标", AppIcons.Mouse),
        new("history", "05", "记录", AppIcons.History),
        new("settings", "06", "设置", AppIcons.Settings),
    ];

    static readonly RangeKind[] s_rangeKinds =
    [
        RangeKind.Today,
        RangeKind.Yesterday,
        RangeKind.Last7Days,
        RangeKind.Last30Days,
        RangeKind.ThisMonth,
        RangeKind.Custom,
    ];

    readonly State<string?> _pageId = new((string?)null);
    readonly State<StatsSnapshot?> _snapshot = new((StatsSnapshot?)null);
    readonly State<bool> _loading = new(true);
    readonly State<int> _rangeRev = new(0);
    readonly State<int> _liveRev = new(0);
    readonly State<int> _prefsRev = new(0);
    readonly State<int> _windowRev = new(0);
    readonly State<DateTime> _now = new(DateTime.Now);

    readonly object _reloadGate = new();
    Window? _titleBarWindow;
    bool _dirty;
    bool _reloading;
    int _loadVersion;
    int _appliedIdleGap = AppServices.Prefs.IdleGapMinutes;
    DateOnly _lastToday = DateOnly.FromDateTime(DateTime.Now);

    /// <summary>可选的初始页面（无头预览用）；未设置时跟随导航请求。</summary>
    public string? InitialPage { get; set; }

    string ActivePageId => _pageId.Value ?? NormalizePage(InitialPage);

    RangeSelection ActiveRange
    {
        get
        {
            _ = _rangeRev.Value;
            return AppServices.Range.Current;
        }
    }

    RangeKind ActiveKind
    {
        get
        {
            _ = _rangeRev.Value;
            return AppServices.Range.SelectedKind;
        }
    }

    bool IsCustomRange => ActiveKind == RangeKind.Custom;

    bool ShowRangeSelector => ActivePageId is not ("settings" or "live");

    IReadOnlyList<RangeKind> RangeKinds => s_rangeKinds;

    string CurrentCode
    {
        get
        {
            string page = ActivePageId;
            for (int i = 0; i < NavItems.Count; i++)
                if (NavItems[i].Id == page) return NavItems[i].Code;
            return "00";
        }
    }

    string RangeOptionClass(RangeKind kind) => kind == ActiveKind ? "kt-range-item is-active" : "kt-range-item";

    string ClockText => _now.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    string DateText => Fmt.ShortDate(_now.Value) + " " + Fmt.Weekday(_now.Value);

    DateOnly? CustomStartDate
    {
        get
        {
            _ = _rangeRev.Value;
            return DateOnly.FromDateTime(AppServices.Range.CustomStart);
        }
    }

    DateOnly? CustomEndDate
    {
        get
        {
            _ = _rangeRev.Value;
            return DateOnly.FromDateTime(AppServices.Range.CustomEnd);
        }
    }

    string CurrentTitle => ActivePageId switch
    {
        "live" => "今日实时",
        "keyboard" => "键盘热力图",
        "mouse" => "鼠标分析",
        "history" => "输入记录",
        "settings" => "设置",
        _ => "总览",
    };

    string CurrentSubtitle
    {
        get
        {
            RangeSelection range = ActiveRange;
            string page = ActivePageId;
            return page switch
            {
                "live" => "键盘、鼠标与指针位置实时舞台 · 今日累计",
                "keyboard" => "按键频率热力图与单键明细 · " + range.Label,
                "mouse" => "点击构成、滚轮方向与时段分布 · " + range.Label,
                "history" => "浏览、筛选与定位所选时间范围内的输入事件 · " + range.Label,
                "settings" => "启动方式、数据保留、外观与存储管理",
                _ => range.Label + " · " + Fmt.RangeSpan(range),
            };
        }
    }

    string LiveStatusTitle
    {
        get
        {
            _ = _liveRev.Value;
            return AppServices.Live.StatusTitle;
        }
    }

    string LiveStatusDetail
    {
        get
        {
            _ = _liveRev.Value;
            return AppServices.Live.StatusDetail;
        }
    }

    bool IsPausedNow
    {
        get
        {
            _ = _liveRev.Value;
            return AppServices.Live.IsPaused;
        }
    }

    bool CanTogglePause
    {
        get
        {
            _ = _liveRev.Value;
            RecordingStatus status = AppServices.Live.Status;
            return status is RecordingStatus.Running or RecordingStatus.Paused;
        }
    }

    string PauseButtonLabel => IsPausedNow ? "继续记录" : "暂停记录";

    SvgDocument PauseButtonIcon => IsPausedNow ? AppIcons.Play : AppIcons.Pause;

    string StatusDotClass()
    {
        _ = _liveRev.Value;
        RecordingStatus status = AppServices.Live.Status;
        return status switch
        {
            RecordingStatus.Running => "kt-status-dot kt-dot-ok",
            RecordingStatus.Paused => "kt-status-dot kt-dot-warn",
            RecordingStatus.Error or RecordingStatus.NoPermission => "kt-status-dot kt-dot-danger",
            _ => "kt-status-dot kt-dot-idle",
        };
    }

    string NavItemClass(string id) => ActivePageId == id ? "kt-hotbar-slot is-active" : "kt-hotbar-slot";

    bool IsWindowMaximized
    {
        get
        {
            _ = _windowRev.Value;
            return HostWindow?.IsMaximized ?? false;
        }
    }

    bool ShowCaptionButtons => !(OperatingSystem.IsMacOS() && HostWindow is { Options.Decorations: WindowDecorations.ExtendClientArea });

    string MaximizeTip => IsWindowMaximized ? "还原" : "最大化";

    SvgDocument MaximizeIcon => IsWindowMaximized ? AppIcons.WindowRestore : AppIcons.WindowMaximize;

    string? TitleBarStyle
    {
        get
        {
            if (HostWindow is not { } window) return null;
            Thickness insets = window.TitleBarInsets;
            if (insets.Left <= 0 && insets.Right <= 0) return null;
            double left = 12 + insets.Left;
            double right = 12 + insets.Right;
            return "padding-left: " + left.ToString("0.##", CultureInfo.InvariantCulture) + "px; padding-right: " + right.ToString("0.##", CultureInfo.InvariantCulture) + "px;";
        }
    }

    void MinimizeWindow() => HostWindow?.Minimize();

    void ToggleMaximizeWindow() => HostWindow?.ToggleMaximize();

    void CloseWindow() => AppHost.CloseMainWindow();

    void OnWindowStateChanged(Window window) => _windowRev.Value++;

    void OnWindowTitleBarInsetsChanged(Window window) => _windowRev.Value++;

    static string NormalizePage(string? page)
    {
        if (string.IsNullOrEmpty(page)) return "dashboard";
        for (int i = 0; i < NavItems.Count; i++)
            if (NavItems[i].Id == page) return page;
        return "dashboard";
    }

    protected override void OnMount()
    {
        base.OnMount();
        _titleBarWindow = HostWindow;
        if (_titleBarWindow is not null)
        {
            _titleBarWindow.StateChanged += OnWindowStateChanged;
            _titleBarWindow.TitleBarInsetsChanged += OnWindowTitleBarInsetsChanged;
        }
        ThemeManager.AttachFromWindow(HostWindow);
        ThemeManager.Apply(Root, AppServices.Prefs.Theme);
        AppServices.Range.Changed += OnRangeChanged;
        AppServices.DataChanged += OnDataChanged;
        AppServices.UiActiveChanged += OnUiActiveChanged;
        AppServices.Tick += OnTick;
        AppServices.NavigationRequested += Navigate;
        AppServices.Live.StatusChanged += OnLiveStatusChanged;
        AppServices.Prefs.Changed += OnPrefsChanged;
        if (string.IsNullOrEmpty(InitialPage) && AppServices.ConsumePendingNavigation() is { } pending)
            _pageId.Value = NormalizePage(pending);
        RequestReload();
    }

    protected override void OnUnmount()
    {
        if (_titleBarWindow is not null)
        {
            _titleBarWindow.StateChanged -= OnWindowStateChanged;
            _titleBarWindow.TitleBarInsetsChanged -= OnWindowTitleBarInsetsChanged;
            _titleBarWindow = null;
        }
        AppServices.Range.Changed -= OnRangeChanged;
        AppServices.DataChanged -= OnDataChanged;
        AppServices.UiActiveChanged -= OnUiActiveChanged;
        AppServices.Tick -= OnTick;
        AppServices.NavigationRequested -= Navigate;
        AppServices.Live.StatusChanged -= OnLiveStatusChanged;
        AppServices.Prefs.Changed -= OnPrefsChanged;
        base.OnUnmount();
    }

    void Navigate(string page)
    {
        string normalized = NormalizePage(page);
        if (_pageId.Value == normalized) return;
        _pageId.Value = normalized;
        RequestReload();
    }

    void SelectRange(RangeKind kind)
    {
        _ = ActiveKind;
        AppServices.Range.Select(kind);
    }

    void OnCustomStartChanged(DateOnly date) => AppServices.Range.SelectCustom(date.ToDateTime(TimeOnly.MinValue), AppServices.Range.CustomEnd);

    void OnCustomEndChanged(DateOnly date) => AppServices.Range.SelectCustom(AppServices.Range.CustomStart, date.ToDateTime(TimeOnly.MinValue));

    void OnTogglePause() => AppServices.TogglePause();

    void OnRangeChanged()
    {
        AppServices.Post(() =>
        {
            _rangeRev.Value++;
            RequestReload();
        });
    }

    // 窗口隐藏到托盘时跳过统计刷新，重新显示时再补一次加载
    void OnDataChanged()
    {
        if (!AppServices.IsUiActive) return;
        RequestReload();
    }

    void OnUiActiveChanged()
    {
        if (AppServices.IsUiActive) RequestReload();
    }

    void OnTick()
    {
        DateTime now = DateTime.Now;
        _now.Value = now;
        DateOnly today = DateOnly.FromDateTime(now);
        if (today != _lastToday)
        {
            _lastToday = today;
            RequestReload();
        }
        AppServices.Range.Refresh(now);
    }

    void OnLiveStatusChanged() => _liveRev.Value++;

    void OnPrefsChanged()
    {
        AppServices.Post(() =>
        {
            ThemeManager.Apply(Root, AppServices.Prefs.Theme);
            _prefsRev.Value++;
            int idleGap = AppServices.Prefs.IdleGapMinutes;
            if (idleGap != _appliedIdleGap)
            {
                _appliedIdleGap = idleGap;
                RequestReload();
            }
        });
    }

    void RequestReload()
    {
        lock (_reloadGate)
        {
            _dirty = true;
            if (_reloading) return;
            _reloading = true;
        }
        _ = ReloadLoopAsync();
    }

    async Task ReloadLoopAsync()
    {
        try
        {
            while (true)
            {
                lock (_reloadGate)
                {
                    if (!_dirty)
                    {
                        _reloading = false;
                        return;
                    }
                    _dirty = false;
                }
                await LoadAsync();
            }
        }
        catch (Exception ex)
        {
            lock (_reloadGate) _reloading = false;
            AppLog.Warn("Loading statistics failed: " + ex.Message);
        }
    }

    async Task LoadAsync()
    {
        RangeSelection range = ActivePageId == "live"
            ? RangeSelection.Create(RangeKind.Today, DateTime.Now)
            : AppServices.Range.Current;
        int version = Interlocked.Increment(ref _loadVersion);
        StatsSnapshot snapshot = await AppServices.Stats.QueryAsync(range, AppServices.Prefs.IdleGapMinutes);
        AppServices.Post(() =>
        {
            if (version != Volatile.Read(ref _loadVersion)) return;
            _snapshot.Value = snapshot;
            _loading.Value = false;
        });
    }
}
