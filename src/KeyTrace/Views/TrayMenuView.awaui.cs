using System.Globalization;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

public partial class TrayMenuView
{
    public const int PanelWidth = 356;
    public const int PanelHeight = 406;

    readonly State<bool> _opaque = new(false);
    readonly State<TodayCounters> _counters = new(AppServices.Live.Snapshot());
    readonly State<DateTime> _now = new(DateTime.Now);
    readonly State<int> _rev = new(0);

    /// <summary>窗口是否启用了透明背景（圆角面板）；为 false 时直接铺满窗口（直角）。</summary>
    public bool Transparent { get; set; } = true;

    public Action? OpenRequested { get; set; }

    public Action? SettingsRequested { get; set; }

    public Action? TogglePauseRequested { get; set; }

    public Action? DataDirRequested { get; set; }

    public Action? ExitRequested { get; set; }

    /// <summary>透明窗口不可用时回退为不透明铺满模式（由宿主在窗口显示后调用）。</summary>
    public void UseOpaqueFallback() => _opaque.Value = true;

    protected override void OnMount()
    {
        base.OnMount();
        if (!Transparent) _opaque.Value = true;
        _counters.Value = AppServices.Live.Snapshot();
        _now.Value = DateTime.Now;
        ThemeManager.AttachFromWindow(HostWindow);
        ThemeManager.Apply(Root, AppServices.Prefs.Theme);
        AppServices.Tick += OnTick;
        AppServices.Live.StatusChanged += OnStatusChanged;
        AppServices.Prefs.Changed += OnPrefsChanged;
    }

    protected override void OnUnmount()
    {
        AppServices.Tick -= OnTick;
        AppServices.Live.StatusChanged -= OnStatusChanged;
        AppServices.Prefs.Changed -= OnPrefsChanged;
        base.OnUnmount();
    }

    void OnTick()
    {
        _now.Value = DateTime.Now;
        TodayCounters snapshot = AppServices.Live.Snapshot();
        if (!snapshot.Equals(_counters.Value)) _counters.Value = snapshot;
    }

    void OnStatusChanged() => _rev.Value++;

    void OnPrefsChanged() => AppServices.Post(() =>
    {
        ThemeManager.Apply(Root, AppServices.Prefs.Theme);
        _rev.Value++;
    });

    void OnOpen() => OpenRequested?.Invoke();

    void OnSettings() => SettingsRequested?.Invoke();

    void OnTogglePause()
    {
        if (CanTogglePause) TogglePauseRequested?.Invoke();
    }

    void OnDataDir() => DataDirRequested?.Invoke();

    void OnExit() => ExitRequested?.Invoke();

    bool Opaque
    {
        get
        {
            _ = _opaque.Value;
            return _opaque.Value;
        }
    }

    RecordingStatus Status
    {
        get
        {
            _ = _rev.Value;
            return AppServices.Live.Status;
        }
    }

    bool IsPausedNow => Status == RecordingStatus.Paused || AppServices.Live.IsPaused;

    bool CanTogglePause => Status is RecordingStatus.Running or RecordingStatus.Paused;

    TodayCounters Counters => _counters.Value;

    string RootClass() => Opaque
        ? "kt-shell kt-tray-root flex h-full w-full overflow-hidden bg-surface"
        : "kt-shell kt-tray-root flex h-full w-full overflow-hidden bg-transparent";

    string PanelClass() => Opaque
        ? "kt-tray-panel kt-tray-panel-opaque flex h-full w-full flex-col overflow-hidden"
        : "kt-tray-panel flex h-full w-full flex-col overflow-hidden";

    string HeroClass() => Status switch
    {
        RecordingStatus.Paused => "kt-tray-hero kt-tray-hero-paused relative shrink-0 overflow-hidden",
        RecordingStatus.Error or RecordingStatus.NoPermission => "kt-tray-hero kt-tray-hero-danger relative shrink-0 overflow-hidden",
        _ => "kt-tray-hero relative shrink-0 overflow-hidden",
    };

    string HeroDotClass() => Status switch
    {
        RecordingStatus.Running => "kt-hero-dot",
        RecordingStatus.Paused => "kt-hero-dot kt-hero-dot-warn",
        RecordingStatus.Error or RecordingStatus.NoPermission => "kt-hero-dot kt-hero-dot-danger",
        _ => "kt-hero-dot kt-hero-dot-idle",
    };

    string StatusTagClass() => Status switch
    {
        RecordingStatus.Paused => "kt-hero-tag kt-hero-tag-warn",
        RecordingStatus.Error or RecordingStatus.NoPermission => "kt-hero-tag kt-hero-tag-danger",
        _ => "kt-hero-tag",
    };

    string StatusText
    {
        get
        {
            _ = _rev.Value;
            string title = AppServices.Live.StatusTitle;
            return title.Length > 0 ? title : "启动中";
        }
    }

    string ClockText => _now.Value.ToString("HH:mm", CultureInfo.InvariantCulture);

    string DateText
    {
        get
        {
            DateTime now = _now.Value;
            return Fmt.ShortDate(now) + " " + Fmt.Weekday(now);
        }
    }

    string KeysText => Fmt.Compact(Counters.Keys);

    string KeysTitle => "今日按键 " + Fmt.Num(Counters.Keys) + " 次";

    string ClicksText => Fmt.Compact(Counters.Clicks);

    string ClicksTitle => "今日点击 " + Fmt.Num(Counters.Clicks) + " 次";

    string WheelText => Fmt.Compact(Counters.WheelSteps);

    string WheelTitle => "今日滚轮 " + Fmt.Num(Counters.WheelSteps) + " 格";

    string PauseLabel => IsPausedNow ? "继续记录" : "暂停记录";

    SvgDocument PauseIcon => IsPausedNow ? AppIcons.Play : AppIcons.Pause;

    string PauseTileClass() => "kt-tray-action-tile";

    string PauseItemClass() => CanTogglePause ? "kt-tray-item" : "kt-tray-item kt-tray-item-disabled";

    string PauseTip
    {
        get
        {
            if (!CanTogglePause) return "记录状态异常时无法切换暂停";
            return IsPausedNow ? "恢复记录" : "暂停记录";
        }
    }

    IReadOnlyList<string> HotkeyParts()
    {
        _ = _rev.Value;
        if (!AppServices.HotkeyRegistered) return [];
        string? text = Hotkeys.FormatText(AppServices.Prefs.Hotkey);
        if (string.IsNullOrEmpty(text)) return [];
        return text.Split(" + ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    static string KbdClass(string part)
    {
        bool modifier = part is "Ctrl" or "Alt" or "Option" or "Shift" or "Win" or "Cmd";
        return modifier ? "kt-kbd kt-kbd-sm kt-kbd-mod" : "kt-kbd kt-kbd-sm";
    }
}
