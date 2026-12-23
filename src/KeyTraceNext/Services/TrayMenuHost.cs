using System.Runtime.InteropServices;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using KeyTraceNext.Native;

namespace KeyTraceNext.Services;

/// <summary>
/// 自绘托盘菜单的弹出窗口宿主：在鼠标位置附近创建无边框置顶窗口显示 <see cref="TrayMenuView"/>，
/// 失焦或执行操作后关闭；透明背景不可用时自动回退为不透明窗口。
/// </summary>
public sealed class TrayMenuHost : IDisposable
{
    /// <summary>透明窗口四周留给投影的边距（逻辑像素），与 <c>.kt-tray-root</c> 的内边距一致。</summary>
    public const int ShadowMargin = 14;
    const int EdgeGap = 10;
    const int CursorOffsetX = 16;
    const int CursorOffsetY = 8;
    const long ReopenSuppressMs = 280;

    [StructLayout(LayoutKind.Sequential)]
    struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetCursorPos(out POINT point);

    readonly TrayCallbacks _callbacks;
    readonly PlatformBackend? _platform;
    readonly bool _preferTransparent;

    Window? _window;
    long? _deactivatedAt;

    public TrayMenuHost(TrayCallbacks callbacks, PlatformBackend? platform, bool preferTransparent)
    {
        _callbacks = callbacks;
        _platform = platform;
        _preferTransparent = preferTransparent;
    }

    public bool IsOpen => _window is { IsClosed: false, IsVisible: true };

    public void Toggle()
    {
        if (IsOpen)
        {
            CloseWindow();
            return;
        }
        if (_deactivatedAt is { } deactivatedAt && Environment.TickCount64 - deactivatedAt < ReopenSuppressMs) return;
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

        Point cursor = GetCursorInDips(out Screen? screen, out bool hasCursor);
        Rect work = screen?.WorkingArea ?? new Rect(0, 0, 1920, 1080);
        // 无法读取光标（如断开的远程会话）时假定位于托盘所在的工作区右下角
        if (!hasCursor) cursor = new Point(work.Right, work.Bottom);
        float maxX = Math.Max(work.Left + EdgeGap, work.Right - TrayMenuView.PanelWidth - EdgeGap);
        float maxY = Math.Max(work.Top + EdgeGap, work.Bottom - TrayMenuView.PanelHeight - EdgeGap);
        float panelX = Math.Clamp(cursor.X - TrayMenuView.PanelWidth + CursorOffsetX, work.Left + EdgeGap, maxX);
        float panelY = Math.Clamp(cursor.Y - TrayMenuView.PanelHeight - CursorOffsetY, work.Top + EdgeGap, maxY);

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
            _deactivatedAt = Environment.TickCount64;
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

        if (transparent && !SupportsTransparent(window))
        {
            view.UseOpaqueFallback();
            window.Resize(new Size(TrayMenuView.PanelWidth, TrayMenuView.PanelHeight));
            window.Position = new Point(panelX, panelY);
            transparent = false;
        }
        if (!transparent) ApplyOpaqueClearColor(window);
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

    Point GetCursorInDips(out Screen? screen, out bool hasCursor)
    {
        float px = 0, py = 0;
        hasCursor = false;
        if (OperatingSystem.IsWindows() && GetCursorPos(out POINT native))
        {
            px = native.X;
            py = native.Y;
            hasCursor = true;
        }
        Screens? screens = _platform?.Screens;
        if (screens is not null)
        {
            try
            {
                foreach (Screen candidate in screens.All)
                {
                    double scale = candidate.Scaling > 0 ? candidate.Scaling : 1;
                    Point logical = new((float)(px / scale), (float)(py / scale));
                    if (candidate.Bounds.Contains(logical))
                    {
                        screen = candidate;
                        return logical;
                    }
                }
                Screen primary = screens.Primary;
                double primaryScale = primary.Scaling > 0 ? primary.Scaling : 1;
                screen = primary;
                return new Point((float)(px / primaryScale), (float)(py / primaryScale));
            }
            catch (Exception ex)
            {
                AppLog.Warn("Querying screens failed: " + ex.Message);
            }
        }
        screen = null;
        return new Point(px, py);
    }
}
