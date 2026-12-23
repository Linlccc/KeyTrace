using AwA.Arc;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

public sealed record NavItem(string Id, string Label, SvgDocument Icon);

public partial class MainView
{
    public static readonly IReadOnlyList<NavItem> NavItems =
    [
        new("dashboard", "总览", AppIcons.Dashboard),
        new("keyboard", "键盘", AppIcons.Keyboard),
        new("mouse", "鼠标", AppIcons.Mouse),
        new("history", "记录", AppIcons.History),
        new("settings", "设置", AppIcons.Settings),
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

    static readonly SegmentedOption[] s_rangeOptions = BuildRangeOptions();

    static SegmentedOption[] BuildRangeOptions()
    {
        var options = new SegmentedOption[s_rangeKinds.Length];
        for (int i = 0; i < s_rangeKinds.Length; i++)
            options[i] = new SegmentedOption(s_rangeKinds[i].ToString(), RangeSelection.KindLabel(s_rangeKinds[i]));
        return options;
    }

    readonly State<string?> _pageId = new((string?)null);
    readonly State<StatsSnapshot?> _snapshot = new((StatsSnapshot?)null);
    readonly State<bool> _loading = new(true);
    readonly State<int> _rangeRev = new(0);
    readonly State<int> _liveRev = new(0);
    readonly State<int> _prefsRev = new(0);

    readonly object _reloadGate = new();
    bool _dirty;
    bool _reloading;
    int _loadVersion;
    int _appliedIdleGap = AppServices.Prefs.IdleGapMinutes;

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

    bool ShowRangeSelector => ActivePageId != "settings";

    IReadOnlyList<SegmentedOption> RangeOptions => s_rangeOptions;

    string ActiveKindValue => ActiveKind.ToString();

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
            RecordingStatus.Running => "relative size-2.5 shrink-0 rounded-full bg-success",
            RecordingStatus.Paused => "relative size-2.5 shrink-0 rounded-full bg-warning",
            RecordingStatus.Error or RecordingStatus.NoPermission => "relative size-2.5 shrink-0 rounded-full bg-danger",
            _ => "relative size-2.5 shrink-0 rounded-full bg-border-strong",
        };
    }

    string StatusPingClass()
    {
        _ = _liveRev.Value;
        RecordingStatus status = AppServices.Live.Status;
        return status switch
        {
            RecordingStatus.Running => "kt-ping kt-ping-ok",
            RecordingStatus.Paused => "kt-ping kt-ping-warn",
            RecordingStatus.Error or RecordingStatus.NoPermission => "kt-ping kt-ping-danger",
            _ => "kt-ping kt-ping-idle",
        };
    }

    string NavItemClass(string id) => ActivePageId == id
        ? "kt-nav-active h-10 min-h-10 w-full justify-start gap-2.5 rounded-control px-3 font-semibold bg-accent-subtle text-accent-strong hover:bg-accent-subtle hover:text-accent-strong"
        : "h-10 min-h-10 w-full justify-start gap-2.5 rounded-control px-3 font-medium";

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
        AppServices.Range.Changed -= OnRangeChanged;
        AppServices.DataChanged -= OnDataChanged;
        AppServices.UiActiveChanged -= OnUiActiveChanged;
        AppServices.Tick -= OnTick;
        AppServices.NavigationRequested -= Navigate;
        AppServices.Live.StatusChanged -= OnLiveStatusChanged;
        AppServices.Prefs.Changed -= OnPrefsChanged;
        base.OnUnmount();
    }

    void Navigate(string page) => _pageId.Value = NormalizePage(page);

    void SelectRange(RangeKind kind)
    {
        _ = ActiveKind;
        AppServices.Range.Select(kind);
    }

    void OnRangeValueChanged(string value)
    {
        if (Enum.TryParse(value, out RangeKind kind)) SelectRange(kind);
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

    void OnTick() => AppServices.Range.Refresh(DateTime.Now);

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
        RangeSelection range = AppServices.Range.Current;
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
