using AwAUI;
using AwAUI.Css;
using AwAUI.Platform;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Views;

namespace KeyTrace.Services;

/// <summary>
/// 自绘托盘菜单的弹出窗口宿主：在主显示器上靠近托盘的一角创建无边框置顶窗口显示 <see cref="TrayMenuView"/>，
/// 点击菜单外部、按 Esc 或执行操作后关闭；透明背景不可用时自动回退为不透明窗口。
/// </summary>
public sealed class TrayMenuHost : IDisposable
{
    const int EdgeGap = 10;
    const long DismissSuppressMs = 600;

    readonly TrayCallbacks _callbacks;
    readonly PlatformBackend? _platform;

    Window? _window;
    MacPopupDismiss? _outsideWatch;
    long? _dismissedAt;

    public TrayMenuHost(TrayCallbacks callbacks, PlatformBackend? platform)
    {
        _callbacks = callbacks;
        _platform = platform;
    }

    public bool IsOpen => _window is { IsClosed: false, IsVisible: true };

    /// <summary>菜单是否刚刚因失焦或点击菜单外部而关闭，用于抑制紧随其后的托盘单击再次展开菜单。</summary>
    public bool WasRecentlyDismissed => _dismissedAt is { } dismissedAt && Environment.TickCount64 - dismissedAt < DismissSuppressMs;

    public void Toggle()
    {
        if (IsOpen)
        {
            CloseWindow();
            return;
        }
        if (WasRecentlyDismissed) return;
        try
        {
            Show();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Showing tray menu failed: " + ex.Message);
            CloseWindow();
        }
    }

    public void Close() => CloseWindow();

    public void Dispose() => CloseWindow();

    void Show()
    {
        CloseWindow();

        (Rect bounds, Rect work) = QueryPrimaryScreen();
        float scale = UiScale.Effective(AppServices.Prefs.UiScale, work) / 100f;
        Size size = new(TrayMenuView.PanelWidth * scale, TrayMenuView.PanelHeight * scale);
        bool top = OperatingSystem.IsMacOS()
            || (OperatingSystem.IsLinux() && IsLinuxTrayOnTop(bounds, work, Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")));

        TrayMenuView view = new()
        {
            Transparent = true,
            ContentScale = scale,
            OpenRequested = page => Act(() => _callbacks.OpenPage(page)),
            TogglePauseRequested = _callbacks.TogglePause,
            DismissRequested = () => PostToUi(CloseWindow),
            DataDirRequested = () => Act(_callbacks.OpenDataDir),
            ExitRequested = () => Act(_callbacks.Exit),
        };

        Window window = new(new WindowOptions
        {
            Title = AppConstants.AppName + " 托盘菜单",
            Size = size,
            Resizable = false,
            StartupLocation = WindowStartupLocation.Manual,
            Position = Place(work, size, top),
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = true,
            CanActivate = true,
            Decorations = WindowDecorations.None,
            // 圆角统一由视图面板绘制，关闭系统外框圆角避免与面板圆角叠加出现双圆角
            CornerPreference = WindowCornerPreference.None,
            TransparentBackground = true,
            Backdrop = WindowBackdrop.None,
        })
        {
            Content = view,
        };
        // 菜单面板自带圆角，让根元素透明，避免主题给 :root 铺的底色从圆角外露出来
        window.Styles.Add(StyleSheet.Parse(":root { background-color: transparent; }", "TrayMenuHost"));

        window.Deactivated += _ => Dismiss(window);
        window.Closed += _ =>
        {
            if (!ReferenceEquals(_window, window)) return;
            StopWatching();
            _window = null;
        };

        _window = window;
        window.Show();

        // 透明窗口取决于实际生效的渲染后端，显示后才能确定
        bool transparent = SupportsTransparent(window);
        if (!transparent) view.UseOpaqueFallback();
        // 先接入 AwAUI 系统外观偏好（跨平台），再据此决定不透明窗口的底色
        ThemeManager.AttachFromWindow(window);
        if (!transparent) ApplyOpaqueClearColor(window);
        window.Activate();
        WatchOutside(window);
    }

    /// <summary>macOS 上补充框架收不到的失焦情形；其余平台的 <see cref="Window.Deactivated"/> 已经覆盖。</summary>
    void WatchOutside(Window window)
    {
        if (!OperatingSystem.IsMacOS() || window.TryGetPlatformHandle() is not { IsValid: true } handle) return;
        _outsideWatch = MacPopupDismiss.Watch(handle.Handle, () => Dismiss(window), () => PostToUi(() =>
        {
            // 应用激活过程中焦点可能短暂离开又回来，以切换完成后的状态为准
            if (ReferenceEquals(_window, window) && !window.IsActive) Dismiss(window);
        }));
    }

    void StopWatching()
    {
        _outsideWatch?.Dispose();
        _outsideWatch = null;
    }

    /// <summary>因用户转向别处而关闭；异步执行，避免在激活切换的消息分发过程中同步销毁窗口。</summary>
    void Dismiss(Window window)
    {
        if (!ReferenceEquals(_window, window)) return;
        _dismissedAt = Environment.TickCount64;
        PostToUi(() => CloseIf(window));
    }

    /// <summary>菜单贴着工作区右上角或右下角；工作区放不下时保证左上角可见。</summary>
    internal static Point Place(Rect work, Size size, bool top)
    {
        float left = work.Left + EdgeGap, upper = work.Top + EdgeGap;
        return new Point(
            Math.Max(left, work.Right - size.Width - EdgeGap),
            top ? upper : Math.Max(upper, work.Bottom - size.Height - EdgeGap));
    }

    /// <summary>
    /// Linux 托盘是否在屏幕顶部。GNOME（Ubuntu 默认桌面）与 Unity 固定在顶栏；其余桌面看哪一侧被面板占用，
    /// 上下都有面板时（如 MATE）托盘在上方。AwAUI 不提供托盘图标的坐标，只能据此推断。
    /// </summary>
    internal static bool IsLinuxTrayOnTop(Rect bounds, Rect work, string? desktop)
        => desktop is not null && (desktop.Contains("GNOME", StringComparison.OrdinalIgnoreCase) || desktop.Contains("Unity", StringComparison.OrdinalIgnoreCase))
            || work.Top > bounds.Top;

    (Rect Bounds, Rect Work) QueryPrimaryScreen()
    {
        try
        {
            Screens? screens = _platform?.Screens;
            if (screens is not null) return (screens.Primary.Bounds, screens.Primary.WorkingArea);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Querying screens failed: " + ex.Message);
        }
        Rect fallback = new(0, 0, 1920, 1080);
        return (fallback, fallback);
    }

    void Act(Action action)
    {
        CloseWindow();
        try
        {
            action();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Tray menu action failed: " + ex.Message);
        }
    }

    void CloseIf(Window window)
    {
        if (ReferenceEquals(_window, window)) CloseWindow();
    }

    void CloseWindow()
    {
        StopWatching();
        Window? window = _window;
        _window = null;
        if (window is null || window.IsClosed) return;
        try
        {
            window.Close();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Closing tray menu failed: " + ex.Message);
        }
    }

    void PostToUi(Action action)
    {
        AwAUI.Threading.IDispatcher? dispatcher = _platform?.Dispatcher;
        if (dispatcher is not null) dispatcher.Post(action);
        else action();
    }

    static bool SupportsTransparent(Window window)
    {
        if (!window.Capabilities.HasFlag(WindowCapabilities.TransparentBackground)) return false;
        string? backend = window.Host?.BackendName;
        return backend is not null && !backend.StartsWith("Software", StringComparison.OrdinalIgnoreCase);
    }

    static void ApplyOpaqueClearColor(Window window)
    {
        if (window.Host is not { } host) return;
        host.ClearColor = ThemeManager.IsDark(AppServices.Prefs.Theme)
            ? Color.FromRgb(0x1a, 0x1a, 0x2e)
            : Color.FromRgb(0xf4, 0xf1, 0xe8);
    }
}
