using System.Globalization;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

public sealed record TrayStat(string Label, string Value, string Tip, string Page, SvgDocument Icon, string Tone);

/// <summary>托盘菜单：当前战况、今日数据与任务，以及打开页面、暂停和退出。</summary>
public partial class TrayMenuView
{
    public const int PanelWidth = 360;
    public const int PanelHeight = 508;

    static readonly IReadOnlyList<NavItem> s_slots = [.. MainView.NavItems.Where(item => item.Id is "dashboard" or "keyboard" or "mouse" or "history" or "settings")];

    readonly State<bool> _opaque = new(false);
    readonly State<TodayCounters> _counters = new(AppServices.Live.Snapshot());
    readonly State<DateTime> _now = new(DateTime.Now);
    readonly State<int> _rev = new(0);
    readonly State<PlayerState?> _player = new(AppServices.Game.State);
    UIRoot? _keyRoot;

    /// <summary>窗口是否启用了透明背景；为 false 时根元素铺不透明底色。</summary>
    public bool Transparent { get; set; } = true;

    /// <summary>界面缩放倍数，由宿主按屏幕大小算好。</summary>
    public float ContentScale { get; set; } = 1;

    /// <summary>打开主窗口；参数为页面标识，null 表示停留在当前页面。</summary>
    public Action<string?>? OpenRequested { get; set; }

    public Action? TogglePauseRequested { get; set; }

    /// <summary>按 Esc 关闭菜单。</summary>
    public Action? DismissRequested { get; set; }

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
        if (HostWindow?.Host is { } host) host.ContentScale = ContentScale;
        _keyRoot = Root;
        if (_keyRoot is not null) _keyRoot.Input.PreviewKeyDown += OnKeyDown;
        ThemeManager.AttachFromWindow(HostWindow);
        ThemeManager.Apply(Root, AppServices.Prefs.Theme);
        AppServices.Tick += OnTick;
        AppServices.Live.StatusChanged += OnStatusChanged;
        AppServices.Prefs.Changed += OnPrefsChanged;
        AppServices.Game.Changed += OnGameChanged;
        AppServices.Game.Refresh();
    }

    protected override void OnUnmount()
    {
        AppServices.Tick -= OnTick;
        AppServices.Live.StatusChanged -= OnStatusChanged;
        AppServices.Prefs.Changed -= OnPrefsChanged;
        AppServices.Game.Changed -= OnGameChanged;
        if (_keyRoot is not null) _keyRoot.Input.PreviewKeyDown -= OnKeyDown;
        _keyRoot = null;
        base.OnUnmount();
    }

    void OnTick()
    {
        _now.Value = DateTime.Now;
        AppServices.Game.Refresh();
        TodayCounters snapshot = AppServices.Live.Snapshot();
        if (!snapshot.Equals(_counters.Value)) _counters.Value = snapshot;
    }

    PlayerState? Player => _player.Value;

    void OnGameChanged() => _player.Value = AppServices.Game.State;

    void OnStatusChanged() => _rev.Value++;

    void OnPrefsChanged() => AppServices.Post(() =>
    {
        ThemeManager.Apply(Root, AppServices.Prefs.Theme);
        _rev.Value++;
    });

    void OnKeyDown(KeyEvent e)
    {
        if (e.PhysicalKey != PhysicalKey.Escape || DismissRequested is null) return;
        e.PreventDefault();
        DismissRequested();
    }

    void Open(string? page) => OpenRequested?.Invoke(page);

    void OnTogglePause()
    {
        if (CanTogglePause) TogglePauseRequested?.Invoke();
    }

    void OnDataDir() => DataDirRequested?.Invoke();

    void OnExit() => ExitRequested?.Invoke();

    bool Opaque => _opaque.Value;

    RecordingStatus Status
    {
        get
        {
            _ = _rev.Value;
            return AppServices.Live.Status;
        }
    }

    bool IsPausedNow => Status == RecordingStatus.Paused;

    bool CanTogglePause => Status is RecordingStatus.Running or RecordingStatus.Paused;

    TodayCounters Counters => _counters.Value;

    string RootClass()
    {
        _ = _rev.Value;
        string cls = "kt-shell kt-tray-root flex h-full w-full overflow-hidden";
        if (Opaque) cls += " kt-tray-root-opaque";
        if (!AppServices.Prefs.Animations) cls += " no-motion";
        return cls;
    }

    BattleState Battle => GameRules.BattleOf(GameRules.XpOf(Counters));

    MonsterKind Foe => PixelSprites.Monster(Battle);

    string SceneClass => Battle.IsBoss ? "kt-battle kt-tray-scene is-boss" : "kt-battle kt-tray-scene";

    string HpClass => Battle.Hp * 4 <= Battle.MaxHp ? "kt-hp-fill is-low" : "kt-hp-fill";

    static IReadOnlyList<NavItem> Slots => s_slots;

    string XpText => Player is { } p ? $"{Fmt.Num(p.LevelXp)} / {Fmt.Num(p.LevelNeed)}" : "—";

    IReadOnlyList<TrayStat> Stats =>
    [
        new("今日按键", Fmt.Compact(Counters.Keys), $"今日按键 {Fmt.Num(Counters.Keys)} 次，打开键盘页", "keyboard", AppIcons.Keyboard, "kt-fill-sea-light"),
        new("今日点击", Fmt.Compact(Counters.Clicks), $"今日点击 {Fmt.Num(Counters.Clicks)} 次，打开鼠标页", "mouse", AppIcons.PointerClick, "kt-fill-gold-light"),
        new("今日滚轮", Fmt.Compact(Counters.WheelSteps), $"今日滚轮 {Fmt.Num(Counters.WheelSteps)} 格，打开鼠标页", "mouse", AppIcons.Mouse, "kt-fill-coral-light"),
    ];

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

    string PauseLabel => IsPausedNow ? "继续记录" : "暂停记录";

    SvgDocument PauseIcon => IsPausedNow ? AppIcons.Play : AppIcons.Pause;

    string PauseTip
    {
        get
        {
            if (!CanTogglePause) return "记录状态异常时无法切换暂停";
            _ = _rev.Value;
            string? hotkey = AppServices.HotkeyRegistered ? Hotkeys.FormatText(AppServices.Prefs.Hotkey) : null;
            return string.IsNullOrEmpty(hotkey) ? PauseLabel : $"{PauseLabel}（{hotkey}）";
        }
    }
}
