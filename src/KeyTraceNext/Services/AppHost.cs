using System.Diagnostics;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using KeyTraceNext.Native;

namespace KeyTraceNext.Services;

/// <summary>桌面应用组合根：初始化存储、记录服务、托盘、全局快捷键与主窗口。</summary>
public static class AppHost
{
    static string[] s_args = [];
    static PlatformBackend? s_platform;
    static DesktopApplicationLifetime? s_desktop;
    static Window? s_window;
    static StorageService? s_storage;
    static RecordService? s_record;
    static SessionMonitor? s_session;
    static TrayService? s_tray;
    static GlobalHotKeyRegistration? s_hotkey;
    static string s_appliedHotkey = "";
    static IAppearancePreference? s_appearance;
    static Action<bool>? s_appearanceHandler;
    static Timer? s_maintenanceTimer;
    static string? s_pendingPage;
    static bool s_initialized;
    static bool s_shuttingDown;
    static bool s_preferGpu = true;

    public static bool IsSilentStart { get; private set; }

    /// <summary>应用入口最早期调用：目录、日志、全局异常与偏好存储。</summary>
    public static void Prepare(string[] args)
    {
        s_args = args;
        s_preferGpu = !Array.Exists(args, a => a.Equals("--software", StringComparison.OrdinalIgnoreCase));
        AppLog.Init();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => AppLog.Error("Unhandled exception", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLog.Error("Unobserved task exception", e.Exception);
            e.SetObserved();
        };
        DesktopServices.AppId = AppConstants.AppId;
        DesktopServices.Preferences = new JsonFilePreferencesStore(AppPaths.PreferencesPath);
        AppLog.Info($"Starting {AppConstants.AppName} {AppConstants.Version} (args: [{string.Join(' ', args)}])");
    }

    /// <summary>宿主创建时调用，保存平台后端以便向 UI 线程封送操作。</summary>
    public static void AttachPlatform(PlatformBackend platform) => s_platform = platform;

    public static void InitializeServices(DesktopApplicationLifetime desktop)
    {
        s_desktop = desktop;
        if (s_initialized) return;
        s_initialized = true;

        AppPreferences prefs = AppServices.Prefs;
        prefs.Attach(DesktopServices.Preferences);
        bool autostartArg = Array.Exists(s_args, a => a.Equals("--autostart", StringComparison.OrdinalIgnoreCase));
        IsSilentStart = autostartArg && prefs.SilentStart;

        s_storage = new StorageService(AppPaths.DatabasePath);
        AppServices.Configure(s_storage, PostToUi, isDemo: false, s_storage, s_platform?.StorageProvider);
        AppServices.SetPauseHandler(paused => s_record?.SetPaused(paused));
        AppServices.StartTick();

        _ = ReseedTodayAsync();

        s_record = new RecordService(s_storage, AppServices.Live, prefs);
        s_session = new SessionMonitor();
        s_session.Locked += () => s_record?.SetLocked(true);
        s_session.Unlocked += () => s_record?.SetLocked(false);
        s_session.Suspended += () => s_record?.SetSuspended(true);
        s_session.Resumed += () => s_record?.SetSuspended(false);

        if (PlatformPermission.HasHookPermission())
        {
            s_record.Start();
        }
        else
        {
            AppLog.Warn("Hook permission is missing.");
            AppServices.Live.SetStatus(RecordingStatus.NoPermission);
        }

        s_appliedHotkey = prefs.Hotkey;
        ApplyHotkey();

        if (s_platform is not null)
        {
            s_tray = TrayService.TryCreate(s_platform, AppServices.Live, new TrayCallbacks(
                TodayTotals: QueryTodayTotalsAsync,
                Post: PostToUi,
                Open: () => ShowMainWindow(null),
                OpenSettings: () => ShowMainWindow("settings"),
                TogglePause: AppServices.TogglePause,
                OpenDataDir: OpenDataDir,
                Exit: Exit), s_preferGpu);
            if (s_tray is null) AppLog.Warn("Tray icon unavailable; closing the window will exit the application.");
            else AppLog.Info("Tray icon created.");
        }

        prefs.Changed += OnPreferencesChanged;
        s_maintenanceTimer = new Timer(_ => _ = RunMaintenanceAsync(), null, TimeSpan.FromSeconds(6), TimeSpan.FromHours(1));
    }

    /// <summary>重新读取今日累计计数（例如清空数据或恢复备份后）。</summary>
    public static async Task ReseedTodayAsync()
    {
        try
        {
            StorageService? storage = s_storage;
            if (storage is null) return;
            StatsSnapshot today = await storage.QueryAsync(RangeSelection.Create(RangeKind.Today, DateTime.Now), AppServices.Prefs.IdleGapMinutes).ConfigureAwait(false);
            AppServices.Live.SeedToday(today.KeyPresses, today.MouseClicks, today.WheelSteps, today.MoveDistancePx);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Seeding today's live counters failed: " + ex.Message);
        }
    }

    static void ApplyHotkey()
    {
        s_hotkey?.Dispose();
        s_hotkey = null;
        GlobalHotKeyService? service = s_platform?.GetService<GlobalHotKeyService>();
        bool supported = service is { IsSupported: true };
        string text = AppServices.Prefs.Hotkey;
        if (string.IsNullOrWhiteSpace(text))
        {
            AppServices.SetHotkeyState(false, supported);
            AppLog.Info("Global hotkey is disabled.");
            return;
        }
        if (!Hotkeys.TryParse(text, out GlobalHotKeyGesture gesture))
        {
            AppServices.SetHotkeyState(false, supported);
            AppLog.Warn("Global hotkey is invalid: " + text);
            return;
        }
        if (!supported)
        {
            AppServices.SetHotkeyState(false, false);
            return;
        }
        try
        {
            s_hotkey = service!.Register(gesture, AppServices.TogglePause);
            AppServices.SetHotkeyState(s_hotkey is not null, true);
            if (s_hotkey is null) AppLog.Warn($"Global hotkey {Hotkeys.Format(gesture)} is already in use.");
            else AppLog.Info($"Global hotkey registered: {Hotkeys.Format(gesture)}");
        }
        catch (Exception ex)
        {
            AppServices.SetHotkeyState(false, true);
            AppLog.Warn("Global hotkey registration failed: " + ex.Message);
        }
    }

    /// <summary>显示主窗口（可指定初始页面）；窗口尚未创建时按需创建。</summary>
    public static void ShowMainWindow(string? page)
    {
        PostToUi(() =>
        {
            if (s_desktop is null || s_shuttingDown) return;
            if (page is not null) s_pendingPage = page;

            if (s_window is null)
            {
                s_window = CreateMainWindow();
                s_desktop.MainWindow = s_window;
                s_window.Show();
            }
            else
            {
                s_window.BringToFront();
            }

            AppServices.SetUiActive(true);
            ApplyWindowChrome();
            AttachAppearance();

            if (s_pendingPage is not null)
            {
                string target = s_pendingPage;
                s_pendingPage = null;
                AppServices.RequestNavigation(target);
            }
        });
    }

    public static void Exit() => PostToUi(() => s_desktop?.Shutdown(0));

    public static void OpenDataDir()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            Process.Start(new ProcessStartInfo { FileName = AppPaths.DataDir, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Warn("Opening data directory failed: " + ex.Message);
        }
    }

    public static void Shutdown()
    {
        if (s_shuttingDown) return;
        s_shuttingDown = true;
        AppLog.Info("Shutting down.");
        AppServices.StopTick();
        s_maintenanceTimer?.Dispose();
        s_maintenanceTimer = null;
        DetachAppearance();
        s_tray?.Dispose();
        s_tray = null;
        s_hotkey?.Dispose();
        s_hotkey = null;
        s_session?.Dispose();
        s_session = null;
        s_record?.Dispose();
        s_record = null;
        s_storage = null;
        AppServices.SetPauseHandler(null);
    }

    static Window CreateMainWindow()
    {
        Window window = new(new WindowOptions
        {
            Title = "KeyTraceNext · 键鼠使用统计",
            Size = new Size(1280, 830),
            MinWidth = 1180,
            MinHeight = 720,
            Icon = AppIconFactory.CreateAppIcon(),
        })
        {
            Content = new MainView(),
        };

        window.ClosingRequested += args =>
        {
            if (args.Reason != WindowCloseReason.UserClosing) return;
            if (AppServices.Prefs.CloseToTray && s_tray is not null)
            {
                args.Cancel = true;
                window.Hide();
                AppServices.SetUiActive(false);
            }
        };

        window.Closed += _ =>
        {
            AppServices.SetUiActive(false);
            DetachAppearance();
            s_window = null;
            if (!s_shuttingDown) PostToUi(() => s_desktop?.Shutdown(0));
        };

        return window;
    }

    static void ApplyWindowChrome() => ThemeManager.ApplyWindowChrome(s_window, AppServices.Prefs.Theme);

    static void AttachAppearance()
    {
        IAppearancePreference? appearance = s_window?.Host?.Window.GetFeature<IAppearancePreference>();
        if (ReferenceEquals(appearance, s_appearance)) return;
        DetachAppearance();
        if (appearance is null) return;
        s_appearance = appearance;
        // 系统主题变化时 Win32Window 会按系统外观重设标题栏；投递到消息队列末尾以便在其之后重新套用应用主题
        s_appearanceHandler = _ => s_platform?.Dispatcher.Post(ApplyWindowChrome);
        appearance.PrefersDarkChanged += s_appearanceHandler;
    }

    static void DetachAppearance()
    {
        if (s_appearance is not null && s_appearanceHandler is not null)
            s_appearance.PrefersDarkChanged -= s_appearanceHandler;
        s_appearance = null;
        s_appearanceHandler = null;
    }

    static async Task<TodayCounters> QueryTodayTotalsAsync()
    {
        StatsSnapshot snapshot = await AppServices.Stats.QueryAsync(RangeSelection.Create(RangeKind.Today, DateTime.Now), AppServices.Prefs.IdleGapMinutes).ConfigureAwait(false);
        return new TodayCounters(snapshot.KeyPresses, snapshot.MouseClicks, snapshot.WheelSteps, snapshot.MoveDistancePx);
    }

    static void OnPreferencesChanged()
    {
        PostToUi(ApplyWindowChrome);
        string hotkey = AppServices.Prefs.Hotkey;
        if (!string.Equals(hotkey, s_appliedHotkey, StringComparison.Ordinal))
        {
            s_appliedHotkey = hotkey;
            PostToUi(ApplyHotkey);
        }
        if (AppServices.Prefs.Retention != RetentionOption.Forever) _ = RunMaintenanceAsync();
    }

    static async Task RunMaintenanceAsync()
    {
        try
        {
            StorageService? storage = s_storage;
            if (storage is null) return;
            int days = (int)AppServices.Prefs.Retention;
            if (days <= 0) return;
            long cutoff = TimeUtil.ToUnixMs(DateTime.Today.AddDays(-days));
            int removed = await storage.DeleteOlderThanAsync(cutoff).ConfigureAwait(false);
            if (removed > 0) AppLog.Info($"Retention cleanup removed {removed} rows older than {days} days.");
        }
        catch (Exception ex)
        {
            AppLog.Error("Retention cleanup failed", ex);
        }
    }

    static void PostToUi(Action action)
    {
        AwAUI.Threading.IDispatcher? dispatcher = s_platform?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) action();
        else dispatcher.Post(action);
    }
}
