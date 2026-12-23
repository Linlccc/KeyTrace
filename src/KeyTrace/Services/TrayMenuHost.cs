using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Views;

namespace KeyTrace.Services;

/// <summary>
/// 自绘托盘菜单的弹出窗口宿主：在主显示器工作区靠近托盘的一角创建无边框置顶窗口显示 <see cref="TrayMenuView"/>，
/// 失焦或执行操作后关闭；透明背景不可用时自动回退为不透明窗口。
/// </summary>
public sealed class TrayMenuHost : IDisposable
{
    /// <summary>透明窗口四周留给投影的边距（逻辑像素），与 <c>.kt-tray-root</c> 的内边距一致。</summary>
    public const int ShadowMargin = 14;
    const int EdgeGap = 10;
    const long DismissSuppressMs = 600;

    readonly TrayCallbacks _callbacks;
    readonly PlatformBackend? _platform;
    readonly bool _preferTransparent;

    Window? _window;
    long? _dismissedAt;

    public TrayMenuHost(TrayCallbacks callbacks, PlatformBackend? platform, bool preferTransparent)
    {
        _callbacks = callbacks;
        _platform = platform;
        _preferTransparent = preferTransparent;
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
        float maxX = Math.Max(work.Left + EdgeGap, work.Right - TrayMenuView.PanelWidth - EdgeGap);
        float maxY = Math.Max(work.Top + EdgeGap, work.Bottom - TrayMenuView.PanelHeight - EdgeGap);
        float panelX = maxX;
        float panelY = OperatingSystem.IsMacOS() ? Math.Min(work.Top + EdgeGap, maxY) : maxY;

        bool transparent = _preferTransparent;
        int margin = transparent ? ShadowMargin : 0;
        int windowWidth = TrayMenuView.PanelWidth + margin * 2;
        int windowHeight = TrayMenuView.PanelHeight + margin * 2;

        TrayMenuView view = new()
        {
            Transparent = transparent,
            OpenRequested = () => Act(_callbacks.Open),
            SettingsRequested = () => Act(_callbacks.OpenSettings),
            TogglePauseRequested = () => Act(_callbacks.TogglePause),
            DataDirRequested = () => Act(_callbacks.OpenDataDir),
            ExitRequested = () => Act(_callbacks.Exit),
        };

        Window window = new(new WindowOptions
        {
            Title = AppConstants.AppName + " 托盘菜单",
            Size = new Size(windowWidth, windowHeight),
            Resizable = false,
            StartupLocation = WindowStartupLocation.Manual,
            Position = new Point(panelX - margin, panelY - margin),
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = true,
            CanActivate = true,
            Decorations = WindowDecorations.None,
            TransparentBackground = transparent,
            Backdrop = WindowBackdrop.None,
        })
        {
            Content = view,
        };

        window.Deactivated += _ =>
        {
            if (!ReferenceEquals(_window, window)) return;
            _dismissedAt = Environment.TickCount64;
            // 异步关闭，避免在激活切换的消息分发过程中同步销毁窗口
            PostToUi(() => CloseIf(window));
        };
        window.Closed += _ =>
        {
            if (!ReferenceEquals(_window, window)) return;
            _window = null;
        };

        _window = window;
        window.Show();

        if (transparent)
        {
            if (window.Host is { } host)
            {
                // Arc 主题给 :root 铺了不透明底色，透明托盘的阴影边距需要根元素让出透明通道
                host.Root.RootElement.SetStyleOverride("background-color", "transparent");
            }
            if (!SupportsTransparent(window))
            {
                view.UseOpaqueFallback();
                window.Resize(new Size(TrayMenuView.PanelWidth, TrayMenuView.PanelHeight));
                window.Position = new Point(panelX, panelY);
                transparent = false;
            }
        }
        // 先接入 AwAUI 系统外观偏好（跨平台），再据此决定不透明窗口的底色
        ThemeManager.AttachFromWindow(window);
        if (!transparent) ApplyOpaqueClearColor(window);
        window.Activate();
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
            ? Color.FromRgb(19, 16, 38)
            : Color.FromRgb(255, 255, 255);
    }
}
