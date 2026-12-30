using AwAUI;
using AwAUI.Css;
using AwAUI.Platform;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Views;

namespace KeyTrace.Services;

/// <summary>
/// 自绘托盘菜单的弹出窗口宿主：在主显示器工作区靠近托盘的一角创建无边框置顶窗口显示 <see cref="TrayMenuView"/>，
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

        // 使用 AwAUI 显示器服务定位主显示器工作区：Windows / Linux 托盘通常在右下角，macOS 菜单栏在右上角
        Rect work = QueryPrimaryWorkArea();
        float scale = UiScale.Effective(AppServices.Prefs.UiScale, work) / 100f;
        Size size = new(TrayMenuView.PanelWidth * scale, TrayMenuView.PanelHeight * scale);
        float maxX = Math.Max(work.Left + EdgeGap, work.Right - size.Width - EdgeGap);
        float maxY = Math.Max(work.Top + EdgeGap, work.Bottom - size.Height - EdgeGap);
        float panelX = maxX;
        float panelY = OperatingSystem.IsMacOS() ? Math.Min(work.Top + EdgeGap, maxY) : maxY;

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
            Position = new Point(panelX, panelY),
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

    Rect QueryPrimaryWorkArea()
    {
        try
        {
            Screens? screens = _platform?.Screens;
            if (screens is not null) return screens.Primary.WorkingArea;
        }
        catch (Exception ex)
        {
            AppLog.Warn("Querying screens failed: " + ex.Message);
        }
        return new Rect(0, 0, 1920, 1080);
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
