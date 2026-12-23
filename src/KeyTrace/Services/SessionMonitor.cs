using System.Runtime.InteropServices;

namespace KeyTrace.Services;

/// <summary>监听 Windows 会话锁定与系统睡眠/唤醒通知（不可见顶层窗口接收系统广播消息；仅 Windows 可用）。</summary>
public sealed class SessionMonitor : IDisposable
{
    const uint WmDestroy = 0x0002;
    const uint WmClose = 0x0010;
    const uint WmPowerBroadcast = 0x0218;
    const uint WmWtsSessionChange = 0x02B1;

    const int WtsConsoleConnect = 0x1;
    const int WtsConsoleDisconnect = 0x2;
    const int WtsRemoteConnect = 0x3;
    const int WtsRemoteDisconnect = 0x4;
    const int WtsSessionLogon = 0x5;
    const int WtsSessionLogoff = 0x6;
    const int WtsSessionLock = 0x7;
    const int WtsSessionUnlock = 0x8;

    const int PbtApmSuspend = 0x4;
    const int PbtApmResumeSuspend = 0x7;
    const int PbtApmResumeAutomatic = 0x12;

    const string ClassName = "KeyTraceSessionMonitor";

    delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public IntPtr lpszMenuName;
        public IntPtr lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool UnregisterClassW(string lpClassName, IntPtr hInstance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowExW(
        uint dwExStyle, IntPtr lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern int GetMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    static extern IntPtr DispatchMessageW(ref MSG lpMsg);

    [DllImport("user32.dll")]
    static extern void PostQuitMessage(int nExitCode);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    static extern bool WTSRegisterSessionNotification(IntPtr hWnd, uint dwFlags);

    [DllImport("wtsapi32.dll")]
    static extern bool WTSUnRegisterSessionNotification(IntPtr hWnd);

    readonly Thread _thread;
    WndProcDelegate? _wndProc;
    IntPtr _hwnd;
    volatile bool _disposed;

    /// <summary>会话锁定 / 控制台断开 / 注销。</summary>
    public event Action? Locked;

    /// <summary>会话解锁 / 控制台重新连接 / 登录。</summary>
    public event Action? Unlocked;

    /// <summary>系统即将睡眠。</summary>
    public event Action? Suspended;

    /// <summary>系统从睡眠恢复。</summary>
    public event Action? Resumed;

    public SessionMonitor()
    {
        _thread = new Thread(ThreadMain) { IsBackground = true, Name = "SessionMonitor" };
        _thread.Start();
    }

    void ThreadMain()
    {
        _wndProc = WndProc;
        IntPtr className = Marshal.StringToHGlobalUni(ClassName);
        try
        {
            if (!OperatingSystem.IsWindows()) return;
            IntPtr module = GetModuleHandleW(null);
            WNDCLASSEXW wc = new()
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                hInstance = module,
                lpszClassName = className,
            };
            if (RegisterClassExW(ref wc) == 0) return;

            // 不可见顶层窗口（不调用 ShowWindow）：用于接收 WM_POWERBROADCAST 与 WTS 会话通知
            IntPtr hwnd = CreateWindowExW(0, className, "", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, module, IntPtr.Zero);
            if (hwnd == IntPtr.Zero)
            {
                UnregisterClassW(ClassName, module);
                return;
            }
            _hwnd = hwnd;
            if (!WTSRegisterSessionNotification(hwnd, 0)) AppLog.Warn("WTSRegisterSessionNotification failed: " + Marshal.GetLastWin32Error());

            while (GetMessageW(out MSG msg, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref msg);
                DispatchMessageW(ref msg);
            }

            WTSUnRegisterSessionNotification(hwnd);
            _hwnd = IntPtr.Zero;
            UnregisterClassW(ClassName, module);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Session monitor failed: " + ex.Message);
        }
        finally
        {
            Marshal.FreeHGlobal(className);
        }
    }

    IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WmWtsSessionChange:
                switch ((int)wParam)
                {
                    case WtsSessionLock:
                    case WtsConsoleDisconnect:
                    case WtsRemoteDisconnect:
                    case WtsSessionLogoff:
                        Raise(Locked);
                        break;
                    case WtsSessionUnlock:
                    case WtsConsoleConnect:
                    case WtsRemoteConnect:
                    case WtsSessionLogon:
                        Raise(Unlocked);
                        break;
                }
                return IntPtr.Zero;
            case WmPowerBroadcast:
                switch ((int)wParam)
                {
                    case PbtApmSuspend:
                        Raise(Suspended);
                        return new IntPtr(1);
                    case PbtApmResumeSuspend:
                    case PbtApmResumeAutomatic:
                        Raise(Resumed);
                        return new IntPtr(1);
                }
                return IntPtr.Zero;
            case WmDestroy:
                PostQuitMessage(0);
                return IntPtr.Zero;
            case WmClose:
                DestroyWindow(hWnd);
                return IntPtr.Zero;
            default:
                return DefWindowProcW(hWnd, msg, wParam, lParam);
        }
    }

    static void Raise(Action? handler)
    {
        try
        {
            handler?.Invoke();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Session monitor callback failed: " + ex.Message);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        IntPtr hwnd = _hwnd;
        if (hwnd != IntPtr.Zero) PostMessageW(hwnd, WmClose, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(1500);
    }
}
