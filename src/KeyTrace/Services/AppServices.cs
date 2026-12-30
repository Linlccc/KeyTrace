using AwAUI.Platform;

namespace KeyTrace.Services;

/// <summary>界面层共享的应用服务入口（真实应用与无头预览共用）。</summary>
public static class AppServices
{
    static readonly LiveInputState s_live = new();
    static readonly RangeController s_range = new();
    static readonly AppPreferences s_prefs = new();
    static readonly GameProgress s_game = new();
    static IStatsSource s_stats = new NullStatsSource();
    static StorageService? s_storage;
    static StorageProvider? s_storageProvider;
    static Screens? s_screens;
    static Action<Action>? s_post;
    static Action<bool>? s_pauseHandler;
    static Timer? s_tickTimer;
    static string? s_pendingNavigation;
    static volatile bool s_uiActive = true;

    public static LiveInputState Live => s_live;

    public static RangeController Range => s_range;

    public static AppPreferences Prefs => s_prefs;

    /// <summary>等级、每日任务与成就。</summary>
    public static GameProgress Game => s_game;

    public static IStatsSource Stats => s_stats;

    /// <summary>真实存储（演示模式下为 null）。</summary>
    public static StorageService? Storage => s_storage;

    /// <summary>平台文件选择 / 保存对话框服务。</summary>
    public static StorageProvider? StorageProvider => s_storageProvider;

    /// <summary>本机显示器布局（AwAUI 跨平台 Screens 服务；不可用时为 null）。</summary>
    public static Screens? Screens => s_screens;

    /// <summary>是否正在使用演示数据源（无头预览）。</summary>
    public static bool IsDemo { get; private set; }

    public static bool HotkeyRegistered { get; private set; }

    public static bool HotkeySupported { get; private set; }

    /// <summary>最近一次注册全局快捷键的失败原因（成功或未配置时为 None）。</summary>
    public static HotkeyFailureKind HotkeyFailure { get; private set; }

    public static bool AutoStartSupported => StartupRegistration.IsSupported;

    /// <summary>“排除应用”是否可用（前台应用识别目前仅 Windows 支持）。</summary>
    public static bool ExcludedAppsSupported => ForegroundApp.IsSupported;

    public static string DataDir => AppPaths.DataDir;

    /// <summary>主窗口当前是否处于可见（用户可见）状态；隐藏到托盘时为 false。</summary>
    public static bool IsUiActive => s_uiActive;

    /// <summary>新数据已写入存储。</summary>
    public static event Action? DataChanged;

    /// <summary>约 1 秒一次的 UI 线程节拍。</summary>
    public static event Action? Tick;

    /// <summary>主窗口可见性变化（隐藏到托盘 / 重新显示）。</summary>
    public static event Action? UiActiveChanged;

    /// <summary>请求切换到指定页面（"live" / "hero" / "dashboard" / "keyboard" / "mouse" / "history" / "settings"）。</summary>
    public static event Action<string>? NavigationRequested;

    public static void Configure(IStatsSource stats, Action<Action>? post, bool isDemo, StorageService? storage = null, StorageProvider? storageProvider = null)
    {
        s_stats = stats;
        s_post = post;
        IsDemo = isDemo;
        s_storage = storage;
        s_storageProvider = storageProvider;
        s_live.SetDispatcher(post);
        stats.DataChanged += RaiseDataChanged;
        s_game.Attach(stats, s_live, Post);
    }

    public static void SetScreens(Screens? screens) => s_screens = screens;

    public static void SetPauseHandler(Action<bool>? handler) => s_pauseHandler = handler;

    public static void SetHotkeyState(bool registered, bool supported, HotkeyFailureKind failure = HotkeyFailureKind.None)
    {
        HotkeyRegistered = registered;
        HotkeySupported = supported;
        HotkeyFailure = registered ? HotkeyFailureKind.None : failure;
    }

    public static void SetUiActive(bool active)
    {
        if (s_uiActive == active) return;
        s_uiActive = active;
        UiActiveChanged?.Invoke();
    }

    public static void RaiseDataChanged() => Post(() => DataChanged?.Invoke());

    public static void RequestPause(bool paused) => s_pauseHandler?.Invoke(paused);

    /// <summary>切换暂停状态；尚未开始记录（无权限 / 异常）时忽略，避免快捷键让状态与界面不一致。</summary>
    public static void TogglePause()
    {
        if (s_live.CanTogglePause) RequestPause(!s_live.IsPaused);
    }

    public static void RequestNavigation(string page)
    {
        s_pendingNavigation = page;
        Post(() => NavigationRequested?.Invoke(page));
    }

    /// <summary>取出尚未被界面消费的跳转请求（界面挂载晚于请求时使用）。</summary>
    public static string? ConsumePendingNavigation()
    {
        string? page = s_pendingNavigation;
        s_pendingNavigation = null;
        return page;
    }

    /// <summary>把操作封送到 UI 线程（未配置调度器时直接执行）。</summary>
    public static void Post(Action action)
    {
        Action<Action>? post = s_post;
        if (post is null) action();
        else post(action);
    }

    public static void StartTick()
    {
        s_tickTimer ??= new Timer(_ => Post(() => Tick?.Invoke()), null, 1000, 1000);
    }

    public static void StopTick()
    {
        s_tickTimer?.Dispose();
        s_tickTimer = null;
    }
}

/// <summary>全局快捷键未注册的原因。</summary>
public enum HotkeyFailureKind
{
    None,
    Disabled,
    Unsupported,
    Invalid,
    UnsupportedKey,
    InUse,
    Failed,
}

/// <summary>尚未接入数据源时的占位实现。</summary>
public sealed class NullStatsSource : IStatsSource
{
    public event Action? DataChanged
    {
        add { }
        remove { }
    }

    public event Action? HistoryChanged
    {
        add { }
        remove { }
    }

    public Task<CareerHistory> QueryCareerAsync(DateOnly today, CancellationToken ct = default)
        => Task.FromResult(CareerHistory.Empty);

    public Task<StatsSnapshot> QueryAsync(RangeSelection range, int idleGapMinutes = 5, CancellationToken ct = default)
        => Task.FromResult(StatsSnapshot.Empty(range.StartLocal, range.EndLocalExclusive, idleGapMinutes));

    public Task<EventPage> QueryEventsAsync(EventQuery query, CancellationToken ct = default)
        => Task.FromResult(EventPage.Empty());

    public Task<StorageInfo> GetStorageInfoAsync(CancellationToken ct = default)
        => Task.FromResult(new StorageInfo(0, 0, 0, null));

    public Task ClearAllAsync(CancellationToken ct = default) => Task.CompletedTask;
}
