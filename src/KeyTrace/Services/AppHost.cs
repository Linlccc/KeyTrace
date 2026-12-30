using System.Diagnostics;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Views;

namespace KeyTrace.Services;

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
    static Timer? s_maintenanceTimer;
    static string? s_pendingPage;
    static bool s_initialized;
    static bool s_shuttingDown;
    static RetentionOption s_appliedRetention;

    public static bool IsSilentStart { get; private set; }

    /// <summary>应用入口最早期调用：目录、日志、全局异常与偏好存储。</summary>
    public static void Prepare(string[] args)
    {
        s_args = args;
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
    public static void AttachPlatform(PlatformBackend platform)
    {
        s_platform = platform;
        try
        {
            AppServices.SetScreens(platform.Screens);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Querying screens failed: " + ex.Message);
            AppServices.SetScreens(null);
        }
        // X11 / Wayland 通过平台服务暴露系统深浅色偏好；Windows / macOS 偏好挂在窗口上，由窗口挂载时接入
        if (platform.GetService<IAppearancePreference>() is { } appearance) ThemeManager.AttachAppearance(appearance);
    }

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

        s_record = new RecordService(s_storage, AppServices.Live, prefs);
        // 会话锁定 / 睡眠监听目前仅有 Windows 实现；AwAUI 暂无跨平台的电源与会话事件服务
        if (OperatingSystem.IsWindows())
        {
            s_session = new SessionMonitor();
            s_session.Locked += () => s_record?.SetLocked(true);
            s_session.Unlocked += () => s_record?.SetLocked(false);
            s_session.Suspended += () => s_record?.SetSuspended(true);
            s_session.Resumed += () => s_record?.SetSuspended(false);
        }

        // macOS 静默启动时不显示 Dock 图标，从托盘唤出窗口时再恢复
        if (IsSilentStart) MacDockPolicy.HideFromDock();

        // macOS 非静默启动时弹出“辅助功能”授权提示；未授权时由 RecordService 看门狗持续检测，授权后自动开始记录
        if (!IsSilentStart) PlatformPermission.RequestHookPermission();
        s_record.Start();
        _ = SeedTodayAsync();

        s_appliedHotkey = prefs.Hotkey;
        ApplyHotkey();

        if (s_platform is not null) CreateTray();

        s_appliedRetention = prefs.Retention;
        prefs.Changed += OnPreferencesChanged;
        ThemeManager.SystemThemeChanged += OnSystemThemeChanged;
        s_maintenanceTimer = new Timer(_ => _ = RunMaintenanceAsync(), null, TimeSpan.FromSeconds(6), TimeSpan.FromHours(1));
    }

    /// <summary>执行会改变历史数据的操作（清空、恢复备份），并与正在进行的记录协调。</summary>
    public static Task ChangeHistoryAsync(Func<Task> operation)
        => s_record is { } record ? record.SynchronizeAsync(operation) : operation();

    static async Task SeedTodayAsync()
    {
        try
        {
            if (s_record is { } record) await record.SynchronizeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Seeding today's live counters failed: " + ex.Message);
        }
    }

    static void CreateTray()
    {
        if (s_tray is not null || s_shuttingDown || s_platform is null) return;
        s_tray = TrayService.TryCreate(s_platform, AppServices.Live, new TrayCallbacks(
            Post: PostToUi,
            OpenPage: ShowMainWindow,
            TogglePause: AppServices.TogglePause,
            OpenDataDir: OpenDataDir,
            Exit: Exit));
        if (s_tray is null) AppLog.Warn("Tray icon unavailable; closing the window will exit the application.");
        else AppLog.Info("Tray icon created.");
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
            AppServices.SetHotkeyState(false, supported, HotkeyFailureKind.Disabled);
            AppLog.Info("Global hotkey is disabled.");
            return;
        }
        if (!Hotkeys.TryParse(text, out GlobalHotKeyGesture gesture, out HotkeyParseResult parseResult))
        {
            bool unsupportedKey = parseResult == HotkeyParseResult.UnsupportedKey;
            AppServices.SetHotkeyState(false, supported, unsupportedKey ? HotkeyFailureKind.UnsupportedKey : HotkeyFailureKind.Invalid);
            AppLog.Warn(unsupportedKey
                ? "Global hotkey uses a key that is not supported on this platform: " + text
                : "Global hotkey is invalid: " + text);
            return;
        }
        if (!supported)
        {
            AppServices.SetHotkeyState(false, false, HotkeyFailureKind.Unsupported);
            return;
        }
        try
        {
            s_hotkey = service!.Register(gesture, AppServices.TogglePause);
            AppServices.SetHotkeyState(s_hotkey is not null, true, s_hotkey is null ? HotkeyFailureKind.InUse : HotkeyFailureKind.None);
            if (s_hotkey is null) AppLog.Warn($"Global hotkey {Hotkeys.Format(gesture)} is already in use.");
            else AppLog.Info($"Global hotkey registered: {Hotkeys.Format(gesture)}");
        }
        catch (Exception ex)
        {
            AppServices.SetHotkeyState(false, true, HotkeyFailureKind.Failed);
            AppLog.Warn("Global hotkey registration failed: " + ex.Message);
        }
    }

    /// <summary>录制新快捷键期间暂时注销当前快捷键，避免按下旧组合时切换暂停状态。</summary>
    public static void SuspendHotkey()
    {
        s_hotkey?.Dispose();
        s_hotkey = null;
    }

    public static void ResumeHotkey()
    {
        if (s_hotkey is null && !s_shuttingDown) ApplyHotkey();
    }

    /// <summary>显示主窗口（可指定初始页面）；窗口尚未创建时按需创建。</summary>
    public static void ShowMainWindow(string? page)
    {
        PostToUi(() =>
        {
            if (s_desktop is null || s_shuttingDown) return;
            if (page is not null) s_pendingPage = page;
            MacDockPolicy.ShowInDock();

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

    /// <summary>关闭主窗口：启用“关闭到托盘”时隐藏窗口继续记录，否则退出应用。</summary>
    public static void CloseMainWindow() => PostToUi(() =>
    {
        Window? window = s_window;
        if (window is null || window.IsClosed) return;
        if (CanHideToTray)
        {
            HideToTray(window);
            return;
        }
        window.Close();
    });

    public static void Exit() => PostToUi(() => s_desktop?.Shutdown(0));

    static bool CanHideToTray => AppServices.Prefs.CloseToTray && s_tray is not null;

    static void HideToTray(Window window)
    {
        window.Hide();
        MacDockPolicy.HideFromDock();
        AppServices.SetUiActive(false);
    }

    /// <summary>重新检测输入监听权限（macOS 辅助功能）；授权后立即尝试启动记录。</summary>
    public static bool RecheckHookPermission(bool prompt)
    {
        bool granted = prompt ? PlatformPermission.RequestHookPermission() : PlatformPermission.HasHookPermission();
        if (granted)
        {
            s_record?.RecheckPermission();
            return true;
        }
        AppServices.Live.SetStatus(RecordingStatus.NoPermission, PlatformPermission.HookPermissionMessage);
        return false;
    }

    public static void OpenDataDir()
    {
        string dir = AppPaths.DataDir;
        try
        {
            Directory.CreateDirectory(dir);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Creating data directory failed: " + ex.Message);
            return;
        }
        Launcher? launcher = s_platform?.Launcher;
        if (launcher is { IsSupported: true })
        {
            _ = LaunchFolderAsync(launcher, dir);
            return;
        }
        OpenWithShell(dir);
    }

    /// <summary>用系统默认浏览器打开网页。</summary>
    public static void OpenUrl(string url)
    {
        Launcher? launcher = s_platform?.Launcher;
        if (launcher is { IsSupported: true }) _ = LaunchUrlAsync(launcher, url);
        else OpenWithShell(url);
    }

    static async Task LaunchUrlAsync(Launcher launcher, string url)
    {
        try
        {
            if (await launcher.LaunchUriAsync(new Uri(url)).ConfigureAwait(false)) return;
        }
        catch (Exception ex)
        {
            AppLog.Warn("Opening link via AwAUI Launcher failed: " + ex.Message);
        }
        OpenWithShell(url);
    }

    static async Task LaunchFolderAsync(Launcher launcher, string dir)
    {
        try
        {
            if (await launcher.LaunchFolderAsync(new LocalStorageFolder(dir)).ConfigureAwait(false)) return;
            AppLog.Warn("AwAUI Launcher could not open the data directory, falling back to the system shell: " + dir);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Opening data directory via AwAUI Launcher failed: " + ex.Message);
        }
        OpenWithShell(dir);
    }

    static void OpenWithShell(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Warn("Opening with the system shell failed: " + ex.Message);
        }
    }

    /// <summary>供 AwAUI Launcher 打开本地目录的最小 <see cref="StorageFolder"/> 实现。</summary>
    sealed class LocalStorageFolder(string path) : StorageFolder
    {
        public override string Path => path;

        public override string Name => System.IO.Path.GetFileName(path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar));
    }

    public static void Shutdown()
    {
        if (s_shuttingDown) return;
        s_shuttingDown = true;
        AppLog.Info("Shutting down.");
        AppServices.StopTick();
        s_maintenanceTimer?.Dispose();
        s_maintenanceTimer = null;
        ThemeManager.SystemThemeChanged -= OnSystemThemeChanged;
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
        // 界面缩放由 MainView 挂载时应用，这里只按缩放后的大小创建窗口
        Rect? workArea = UiScale.WorkAreaOf(null);
        float scale = UiScale.Effective(AppServices.Prefs.UiScale, workArea) / 100f;
        Window window = new(new WindowOptions
        {
            Title = "KeyTrace · 键鼠使用统计",
            Size = UiScale.InitialSize(AppServices.Prefs.UiScale, workArea),
            MinWidth = UiScale.MinWidth * scale,
            MinHeight = UiScale.MinHeight * scale,
            Decorations = WindowDecorations.ExtendClientArea,
            CornerPreference = WindowCornerPreference.None,
            BorderColor = Color.Transparent,
            // macOS 交给 .app 包内的 KeyTrace.icns 决定 Dock 图标；传入 Icon 会被 AwAUI 的低分辨率位图覆盖
            Icon = OperatingSystem.IsMacOS() ? null : AppIconFactory.CreateAppIcon(),
        })
        {
            Content = new MainView(),
        };

        window.ClosingRequested += args =>
        {
            if (args.Reason != WindowCloseReason.UserClosing) return;
            if (!CanHideToTray) return;
            args.Cancel = true;
            HideToTray(window);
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
        // 接入 AwAUI 跨平台系统外观偏好（Windows / macOS 挂在窗口上，X11 / Wayland 已在 AttachPlatform 接入）
        ThemeManager.AttachFromWindow(s_window);
    }

    static void DetachAppearance() => ThemeManager.AttachAppearance(null);

    static void OnSystemThemeChanged()
    {
        if (AppServices.Prefs.Theme != ThemeMode.System) return;
        PostToUi(() => AppServices.Prefs.RaiseChanged());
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
        if (AppServices.Prefs.Retention != s_appliedRetention)
        {
            s_appliedRetention = AppServices.Prefs.Retention;
            _ = RunMaintenanceAsync();
        }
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
