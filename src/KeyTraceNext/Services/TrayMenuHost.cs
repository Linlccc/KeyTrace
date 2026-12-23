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
    const long DismissSuppressMs = 600;
    const int OutsideWatchIntervalMs = 40;
    const int VkLeftButton = 0x01;
    const int VkRightButton = 0x02;
    const int VkMiddleButton = 0x04;
    const int VkXButton1 = 0x05;
    const int VkXButton2 = 0x06;

    [StructLayout(LayoutKind.Sequential)]
    struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, [MarshalAs(UnmanagedType.Bool)] bool attach);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool BringWindowToTop(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetForegroundWindow(IntPtr hwnd);

    readonly TrayCallbacks _callbacks;
    readonly PlatformBackend? _platform;
    readonly bool _preferTransparent;

    Window? _window;
    Timer? _outsideWatch;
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

        if (transparent && !SupportsTransparent(window))
        {
            view.UseOpaqueFallback();
            window.Resize(new Size(TrayMenuView.PanelWidth, TrayMenuView.PanelHeight));
            window.Position = new Point(panelX, panelY);
            transparent = false;
        }
        if (!transparent) ApplyOpaqueClearColor(window);
        ActivatePopup(window);
    }

    void ActivatePopup(Window window)
    {
        // 托盘回调里 ShowWindow 未必能拿到前台（前台锁），显式激活以便点击外部时收到失焦并自动关闭
        window.Activate();
        if (window.IsActive) return;
        IntPtr handle = window.Host?.Window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (handle == IntPtr.Zero) return;
        if (ForceForeground(handle)) return;
        StartOutsideClickWatch(window, handle);
    }

    static bool ForceForeground(IntPtr handle)
    {
        IntPtr foreground = GetForegroundWindow();
        uint currentThread = GetCurrentThreadId();
        uint foregroundThread = foreground == IntPtr.Zero ? 0 : GetWindowThreadProcessId(foreground, out _);
        bool attached = foregroundThread != 0
            && foregroundThread != currentThread
            && AttachThreadInput(currentThread, foregroundThread, true);
        try
        {
            BringWindowToTop(handle);
            SetForegroundWindow(handle);
        }
        finally
        {
            if (attached) AttachThreadInput(currentThread, foregroundThread, false);
        }
        return GetForegroundWindow() == handle;
    }

    void StartOutsideClickWatch(Window window, IntPtr handle)
    {
        // 前台激活被系统拒绝时的兜底：轮询按键按下事件，落在菜单窗口矩形之外即关闭菜单
        if (!OperatingSystem.IsWindows() || !GetWindowRect(handle, out RECT bounds)) return;
        int previous = KeysMask();
        Timer? timer = null;
        timer = new Timer(_ =>
        {
            if (!ReferenceEquals(_window, window) || window.IsClosed)
            {
                timer?.Dispose();
                return;
            }
            int current = KeysMask();
            bool pressed = (current & ~previous) != 0;
            previous = current;
            if (!pressed || !GetCursorPos(out POINT point)) return;
            bool inside = point.X >= bounds.Left && point.X < bounds.Right && point.Y >= bounds.Top && point.Y < bounds.Bottom;
            if (!inside) PostToUi(() => DismissFromOutside(window));
        }, null, OutsideWatchIntervalMs, OutsideWatchIntervalMs);
        _outsideWatch = timer;
    }

    void StopOutsideWatch()
    {
        _outsideWatch?.Dispose();
        _outsideWatch = null;
    }

    void DismissFromOutside(Window window)
    {
        if (!ReferenceEquals(_window, window)) return;
        _dismissedAt = Environment.TickCount64;
        CloseWindow();
    }

    static int KeysMask()
    {
        int mask = 0;
        if ((GetAsyncKeyState(VkLeftButton) & 0x8000) != 0) mask |= 1;
        if ((GetAsyncKeyState(VkRightButton) & 0x8000) != 0) mask |= 2;
        if ((GetAsyncKeyState(VkMiddleButton) & 0x8000) != 0) mask |= 4;
        if ((GetAsyncKeyState(VkXButton1) & 0x8000) != 0) mask |= 8;
        if ((GetAsyncKeyState(VkXButton2) & 0x8000) != 0) mask |= 16;
        return mask;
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
        StopOutsideWatch();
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
