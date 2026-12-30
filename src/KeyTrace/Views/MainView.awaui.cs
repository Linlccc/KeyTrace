using System.Globalization;
using AwAUI;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

public sealed record NavItem(string Id, string Code, string Label, string Desc, SvgDocument Icon);

public sealed record HelpItem(IReadOnlyList<string> Keys, string Text);

public sealed record Toast(int Id, GameNotice Notice, DateTime ExpiresAt);

public partial class MainView
{
    public static readonly IReadOnlyList<NavItem> NavItems =
    [
        new("live", "1", "战斗", "今日实时输入", AppIcons.Swords),
        new("hero", "2", "角色", "等级、每日任务与成就", AppIcons.Hero),
        new("dashboard", "3", "战报", "统计总览与趋势", AppIcons.Dashboard),
        new("keyboard", "4", "键盘", "按键热力图与排行", AppIcons.Keyboard),
        new("mouse", "5", "鼠标", "点击、滚轮与移动", AppIcons.Mouse),
        new("history", "6", "日志", "逐条输入记录", AppIcons.History),
        new("settings", "7", "设置", "记录、外观与数据", AppIcons.Settings),
    ];

    /// <summary>通知停留的秒数，以及同时显示的上限。</summary>
    const int ToastSeconds = 5;
    const int ToastLimit = 4;

    static readonly IReadOnlyList<HelpItem> s_helpItems =
    [
        new(["1", "—", "7"], "直接打开对应页面"),
        new(["Q", "E"], "切换到上一页 / 下一页"),
        new(["[", "]"], "切换统计时间范围"),
        new(["P"], "暂停或继续记录"),
        new([Hotkeys.PrimaryModifierLabel, "+", "−", "0"], "放大、缩小界面，或恢复 100%"),
        new(["H"], "打开或关闭操作说明"),
        new(["Tab", "Enter"], "移动焦点并确认"),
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
    readonly State<string?> _loadError = new((string?)null);
    readonly State<int> _rangeRev = new(0);
    readonly State<int> _liveRev = new(0);
    readonly State<int> _windowRev = new(0);
    readonly State<DateTime> _now = new(DateTime.Now);
    readonly State<PlayerState?> _player = new(AppServices.Game.State);
    readonly State<IReadOnlyList<Toast>> _toasts = new([]);
    readonly State<bool> _helpOpen = new(false);
    readonly State<bool> _windowActive = new(true);

    readonly Lock _reloadGate = new();
    Window? _titleBarWindow;
    UIRoot? _keyRoot;
    KeyCode? _focusKey;
    int _toastSeq;
    bool _dirty;
    bool _reloading;
    int _loadVersion;
    int _appliedIdleGap = AppServices.Prefs.IdleGapMinutes;
    DateOnly _lastToday = DateOnly.FromDateTime(DateTime.Now);

    /// <summary>可选的初始页面（无头预览用）；未设置时跟随导航请求。</summary>
    public string? InitialPage { get; set; }

    IReadOnlyList<HelpItem> HelpItems => s_helpItems;

    /// <summary>失去焦点时暂停循环动画，关闭动效时停用全部动画。</summary>
    string ShellClass
    {
        get
        {
            _ = _windowRev.Value;
            string cls = "kt-shell flex h-screen w-screen flex-col overflow-hidden";
            if (!AppServices.Prefs.Animations) cls += " no-motion";
            if (!_windowActive.Value) cls += " is-idle";
            return cls;
        }
    }

    int PageIndex => IndexOf(ActivePageId);

    static int IndexOf(string page)
    {
        for (int i = 0; i < NavItems.Count; i++)
            if (NavItems[i].Id == page) return i;
        return 0;
    }

    static string NavTip(NavItem item) => $"{item.Desc}（{item.Code}）";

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

    bool ShowRangeSelector => ActivePageId is not ("settings" or "live" or "hero");

    IReadOnlyList<RangeKind> RangeKinds => s_rangeKinds;

    string RangeOptionClass(RangeKind kind) => kind == ActiveKind ? "kt-range-item is-active" : "kt-range-item";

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
        "live" => "今日战斗",
        "hero" => "角色",
        "keyboard" => "键盘热力图",
        "mouse" => "鼠标分析",
        "history" => "冒险日志",
        "settings" => "设置",
        _ => "战报",
    };

    string CurrentSubtitle => ActivePageId switch
    {
        "live" => "每次真实输入都会攻击怪物",
        "hero" => "等级、每日任务与成就",
        "settings" => "记录、外观与数据管理",
        "history" => "逐条输入记录 · " + ActiveRange.Label,
        _ => ActiveRange.Label + " · " + Fmt.RangeSpan(ActiveRange),
    };

    LiveInputState Live
    {
        get
        {
            _ = _liveRev.Value;
            return AppServices.Live;
        }
    }

    string PauseButtonLabel => Live.IsPaused ? "继续记录" : "暂停记录";

    SvgDocument PauseButtonIcon => Live.IsPaused ? AppIcons.Play : AppIcons.Pause;

    string NavItemClass(string id) => ActivePageId == id ? "kt-hotbar-slot is-active" : "kt-hotbar-slot";

    bool IsMacChrome => OperatingSystem.IsMacOS();

    bool IsWindowMaximized
    {
        get
        {
            _ = _windowRev.Value;
            return HostWindow?.IsMaximized ?? false;
        }
    }

    string MaximizeTip => IsWindowMaximized ? "还原" : "最大化";

    SvgDocument MaximizeIcon => IsWindowMaximized ? AppIcons.WindowRestore : AppIcons.WindowMaximize;

    SvgDocument MaximizeGlyph => IsWindowMaximized ? AppIcons.MacGlyphRestore : AppIcons.MacGlyphMaximize;

    void MinimizeWindow() => HostWindow?.Minimize();

    void ToggleMaximizeWindow() => HostWindow?.ToggleMaximize();

    void CloseWindow() => AppHost.CloseMainWindow();

    void OnWindowStateChanged(Window window)
    {
        MacWindowChrome.HideTrafficLights(window);
        _windowRev.Value++;
    }

    void OnWindowTitleBarInsetsChanged(Window window)
    {
        MacWindowChrome.HideTrafficLights(window);
        _windowRev.Value++;
    }

    void OnWindowOpened(Window window) => MacWindowChrome.HideTrafficLights(window);

    static string NormalizePage(string? page)
    {
        if (string.IsNullOrEmpty(page)) return "live";
        for (int i = 0; i < NavItems.Count; i++)
            if (NavItems[i].Id == page) return page;
        return "live";
    }

    protected override void OnMount()
    {
        base.OnMount();
        _titleBarWindow = HostWindow;
        if (_titleBarWindow is not null)
        {
            _titleBarWindow.StateChanged += OnWindowStateChanged;
            _titleBarWindow.TitleBarInsetsChanged += OnWindowTitleBarInsetsChanged;
            _titleBarWindow.Opened += OnWindowOpened;
            _titleBarWindow.IsActiveChanged += OnWindowActiveChanged;
            MacWindowChrome.HideTrafficLights(_titleBarWindow);
        }
        UiScale.ApplyToMainWindow(HostWindow);
        ThemeManager.AttachFromWindow(HostWindow);
        ThemeManager.Apply(Root, AppServices.Prefs.Theme);
        AppServices.Range.Changed += OnRangeChanged;
        AppServices.DataChanged += OnDataChanged;
        AppServices.UiActiveChanged += OnUiActiveChanged;
        AppServices.Tick += OnTick;
        AppServices.NavigationRequested += Navigate;
        AppServices.Live.StatusChanged += OnLiveStatusChanged;
        AppServices.Prefs.Changed += OnPrefsChanged;
        AppServices.Game.Changed += OnGameChanged;
        AppServices.Game.Noticed += OnGameNoticed;
        _keyRoot = Root;
        if (_keyRoot is not null) _keyRoot.Input.PreviewKeyDown += OnShortcut;
        if (string.IsNullOrEmpty(InitialPage) && AppServices.ConsumePendingNavigation() is { } pending)
            _pageId.Value = NormalizePage(pending);
        AppServices.Game.Refresh();
        RequestReload();
    }

    protected override void OnUnmount()
    {
        if (_titleBarWindow is not null)
        {
            _titleBarWindow.StateChanged -= OnWindowStateChanged;
            _titleBarWindow.TitleBarInsetsChanged -= OnWindowTitleBarInsetsChanged;
            _titleBarWindow.Opened -= OnWindowOpened;
            _titleBarWindow.IsActiveChanged -= OnWindowActiveChanged;
            _titleBarWindow = null;
        }
        AppServices.Range.Changed -= OnRangeChanged;
        AppServices.DataChanged -= OnDataChanged;
        AppServices.UiActiveChanged -= OnUiActiveChanged;
        AppServices.Tick -= OnTick;
        AppServices.NavigationRequested -= Navigate;
        AppServices.Live.StatusChanged -= OnLiveStatusChanged;
        AppServices.Prefs.Changed -= OnPrefsChanged;
        AppServices.Game.Changed -= OnGameChanged;
        AppServices.Game.Noticed -= OnGameNoticed;
        if (_keyRoot is not null) _keyRoot.Input.PreviewKeyDown -= OnShortcut;
        _keyRoot = null;
        base.OnUnmount();
    }

    void OnWindowActiveChanged(Window window, bool active) => _windowActive.Value = active;

    void OnGameChanged() => _player.Value = AppServices.Game.State;

    void OnGameNoticed(GameNotice notice)
    {
        Toast toast = new(++_toastSeq, notice, DateTime.Now.AddSeconds(ToastSeconds));
        _toasts.Value = [.. _toasts.Value.Append(toast).TakeLast(ToastLimit)];
    }

    void DismissToast(int id) => _toasts.Value = [.. _toasts.Value.Where(toast => toast.Id != id)];

    static string ToastClass(GameNotice notice) => "kt-toast kt-toast-" + notice.Kind.ToString().ToLowerInvariant();

    static SvgDocument ToastIcon(GameNotice notice) => notice.Kind switch
    {
        GameNoticeKind.LevelUp => AppIcons.ArrowUp,
        GameNoticeKind.Quest => AppIcons.Star,
        _ => AppIcons.Trophy,
    };

    void ToggleHelp() => _helpOpen.Value = !_helpOpen.Peek();

    /// <summary>窗口级快捷键；输入框、快捷键录制与组合键不受影响。</summary>
    void OnShortcut(KeyEvent e)
    {
        if (TryZoom(e)) return;
        if (e.IsRepeat || e.IsComposing || e.Modifiers != KeyModifiers.None || e.Target is InputElement || IsCapturingHotkey(e.Target)) return;
        switch (e.PhysicalKey)
        {
            case >= PhysicalKey.Digit1 and <= PhysicalKey.Digit9 when e.PhysicalKey - PhysicalKey.Digit1 < NavItems.Count:
                Navigate(NavItems[e.PhysicalKey - PhysicalKey.Digit1].Id);
                break;
            case PhysicalKey.KeyQ:
                StepPage(-1);
                break;
            case PhysicalKey.KeyE:
                StepPage(1);
                break;
            case PhysicalKey.BracketLeft when ShowRangeSelector:
                StepRange(-1);
                break;
            case PhysicalKey.BracketRight when ShowRangeSelector:
                StepRange(1);
                break;
            case PhysicalKey.KeyP:
                OnTogglePause();
                break;
            case PhysicalKey.KeyH:
                ToggleHelp();
                break;
            case PhysicalKey.Escape when _helpOpen.Peek():
                _helpOpen.Value = false;
                break;
            default:
                return;
        }
        e.PreventDefault();
        e.StopPropagation();
    }

    /// <summary>Ctrl（macOS 为 Cmd）加 +、-、0 调整界面缩放。</summary>
    bool TryZoom(KeyEvent e)
    {
        KeyModifiers primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        if ((e.Modifiers & ~KeyModifiers.Shift) != primary || IsCapturingHotkey(e.Target)) return false;
        int? direction = e.PhysicalKey switch
        {
            PhysicalKey.Equal or PhysicalKey.NumpadAdd => 1,
            PhysicalKey.Minus or PhysicalKey.NumpadSubtract => -1,
            PhysicalKey.Digit0 or PhysicalKey.Numpad0 => 0,
            _ => null,
        };
        if (direction is not { } step) return false;
        Rect? workArea = UiScale.WorkAreaOf(HostWindow);
        AppServices.Prefs.SetUiScale(UiScale.Step(UiScale.Effective(AppServices.Prefs.UiScale, workArea), step, workArea));
        e.PreventDefault();
        e.StopPropagation();
        return true;
    }

    static bool IsCapturingHotkey(Element? element)
    {
        for (; element is not null; element = element.Parent)
            if (element.HasClass("is-capturing")) return true;
        return false;
    }

    void StepPage(int step) => Navigate(NavItems[(PageIndex + step + NavItems.Count) % NavItems.Count].Id);

    void StepRange(int step)
    {
        int index = Array.IndexOf(s_rangeKinds, AppServices.Range.SelectedKind);
        SelectRange(s_rangeKinds[(index + step + s_rangeKinds.Length) % s_rangeKinds.Length]);
    }

    void OpenHeroPage() => Navigate("hero");

    /// <summary>打开键盘页并选中指定按键。</summary>
    void OpenKey(KeyCode key)
    {
        Navigate("keyboard");
        _focusKey = key;
    }

    void OpenDay(DateOnly date)
    {
        DateTime day = date.ToDateTime(TimeOnly.MinValue);
        AppServices.Range.SelectCustom(day, day);
    }

    void OnOpenSettingsPage() => Navigate("settings");

    void Navigate(string page)
    {
        string normalized = NormalizePage(page);
        if (_pageId.Value == normalized) return;
        _focusKey = null;
        _pageId.Value = normalized;
        RequestReload();
    }

    void SelectRange(RangeKind kind) => AppServices.Range.Select(kind);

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
        if (!AppServices.IsUiActive) return;
        _now.Value = DateTime.Now;
        AppServices.Game.Refresh();
        RequestReload();
    }

    void OnTick()
    {
        DateTime now = DateTime.Now;
        if (AppServices.IsUiActive)
        {
            _now.Value = now;
            AppServices.Game.Refresh();
            if (_toasts.Value.Any(toast => toast.ExpiresAt <= now)) _toasts.Value = [.. _toasts.Value.Where(toast => toast.ExpiresAt > now)];
        }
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
            UiScale.ApplyToMainWindow(HostWindow);
            _windowRev.Value++;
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
        RangeSelection range = ActivePageId is "live" or "hero"
            ? RangeSelection.Create(RangeKind.Today, DateTime.Now)
            : AppServices.Range.Current;
        int version = Interlocked.Increment(ref _loadVersion);
        StatsSnapshot? snapshot = null;
        string? error = null;
        try
        {
            snapshot = await AppServices.Stats.QueryAsync(range, AppServices.Prefs.IdleGapMinutes);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Loading statistics failed: " + ex.Message);
            error = ex.Message;
        }
        AppServices.Post(() =>
        {
            if (version != Volatile.Read(ref _loadVersion)) return;
            if (snapshot is not null) _snapshot.Value = snapshot;
            _loadError.Value = error;
            _loading.Value = false;
        });
    }
}
