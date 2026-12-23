using System.Runtime.InteropServices;
using KeyTraceNext.Services;

namespace KeyTraceNext.Native;

/// <summary>
/// Windows 系统托盘宿主（Shell_NotifyIconW + 隐藏顶层窗口）：左键点击触发 <see cref="LeftClicked"/>，
/// 右键点击触发 <see cref="MenuRequested"/> 以展示自绘菜单；资源管理器重启后自动重新添加图标。
/// </summary>
public sealed unsafe class Win32TrayHost : IDisposable
{
    const uint WM_APP = 0x8000;
    const uint WM_TRAY_CALLBACK = WM_APP + 3;
    const uint WM_LBUTTONUP = 0x0202;
    const uint WM_RBUTTONUP = 0x0205;
    const uint WM_CONTEXTMENU = 0x007B;
    const uint NIM_ADD = 0x0;
    const uint NIM_MODIFY = 0x1;
    const uint NIM_DELETE = 0x2;
    const uint NIF_MESSAGE = 0x1;
    const uint NIF_ICON = 0x2;
    const uint NIF_TIP = 0x4;
    const uint IconId = 1;
    const int IDI_APPLICATION = 32512;
    const int SM_CXSMICON = 49;
    const uint BI_RGB = 0;
    const uint DIB_RGB_COLORS = 0;
    const int ERROR_CLASS_ALREADY_EXISTS = 1410;
    const string ClassName = "KeyTraceNext.TrayHost";
    const string WindowName = "";

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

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
        public char* lpszMenuName;
        public char* lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        public fixed char szTip[128];
        public uint dwState;
        public uint dwStateMask;
        public fixed char szInfo[256];
        public uint uTimeoutOrVersion;
        public fixed char szInfoTitle[64];
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ICONINFO
    {
        public int fIcon;
        public IntPtr hbmMask;
        public IntPtr hbmColor;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr GetModuleHandleW(string? moduleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern ushort RegisterClassExW(WNDCLASSEXW* windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowExW(uint exStyle, char* className, char* windowName, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    static extern IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern uint RegisterWindowMessageW(string message);

    [DllImport("user32.dll")]
    static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr LoadIconW(IntPtr instance, IntPtr iconName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr CreateIconIndirect(ICONINFO* iconInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool Shell_NotifyIconW(uint message, NOTIFYICONDATAW* data);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateDIBSection(IntPtr hdc, BITMAPINFO* bitmapInfo, uint usage, void** bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitCount, IntPtr bits);

    [DllImport("gdi32.dll")]
    static extern int SetBitmapBits(IntPtr bitmap, uint bufferSize, void* bits);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DeleteObject(IntPtr obj);

    static readonly object s_gate = new();
    static readonly Dictionary<IntPtr, Win32TrayHost> s_hosts = [];
    static readonly WndProcDelegate s_wndProc = StaticWndProc;
    static bool s_classRegistered;
    static uint s_taskbarCreatedMessage;

    readonly IntPtr _hwnd;
    IntPtr _hIcon;
    bool _ownsIcon;
    bool _added;
    bool _disposed;
    string _toolTip = "";

    public event Action? LeftClicked;

    public event Action? MenuRequested;

    /// <summary>当前系统 DPI 下托盘小图标的像素边长（失败时回退 32）。</summary>
    public static int RecommendedIconSize
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return 32;
            try
            {
                int size = GetSystemMetrics(SM_CXSMICON);
                return size is > 0 and <= 256 ? size : 32;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                return 32;
            }
        }
    }

    public Win32TrayHost()
    {
        EnsureClassRegistered();
        IntPtr instance = GetModuleHandleW(null);
        fixed (char* className = ClassName)
        fixed (char* windowName = WindowName)
        {
            _hwnd = CreateWindowExW(0, className, windowName, 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
        }
        if (_hwnd == IntPtr.Zero)
            throw new InvalidOperationException($"CreateWindowExW failed (error {Marshal.GetLastWin32Error()}).");
        lock (s_gate) s_hosts[_hwnd] = this;
        _hIcon = LoadIconW(IntPtr.Zero, new IntPtr(IDI_APPLICATION));
        Add();
    }

    public void SetIcon(byte[] rgba, int size)
    {
        if (_disposed || size <= 0) return;
        IntPtr icon = CreateIconFromRgba(rgba, size, size);
        if (icon == IntPtr.Zero) return;
        IntPtr previous = _hIcon;
        bool previousOwned = _ownsIcon;
        _hIcon = icon;
        _ownsIcon = true;
        if (previousOwned && previous != IntPtr.Zero) DestroyIcon(previous);
        Modify();
    }

    public void SetToolTip(string text)
    {
        text ??= "";
        if (_disposed || string.Equals(_toolTip, text, StringComparison.Ordinal)) return;
        _toolTip = text;
        Modify();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        bool wasAdded = _added;
        _added = false;
        if (wasAdded)
        {
            NOTIFYICONDATAW data = default;
            data.cbSize = (uint)sizeof(NOTIFYICONDATAW);
            data.hWnd = _hwnd;
            data.uID = IconId;
            Shell_NotifyIconW(NIM_DELETE, &data);
        }
        if (_hwnd != IntPtr.Zero)
        {
            lock (s_gate) s_hosts.Remove(_hwnd);
            DestroyWindow(_hwnd);
        }
        if (_ownsIcon && _hIcon != IntPtr.Zero) DestroyIcon(_hIcon);
        _hIcon = IntPtr.Zero;
        _ownsIcon = false;
    }

    static void EnsureClassRegistered()
    {
        lock (s_gate)
        {
            if (s_classRegistered) return;
            s_taskbarCreatedMessage = RegisterWindowMessageW("TaskbarCreated");
            fixed (char* className = ClassName)
            {
                WNDCLASSEXW windowClass = default;
                windowClass.cbSize = (uint)sizeof(WNDCLASSEXW);
                windowClass.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProc);
                windowClass.hInstance = GetModuleHandleW(null);
                windowClass.lpszClassName = className;
                if (RegisterClassExW(&windowClass) == 0)
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error != ERROR_CLASS_ALREADY_EXISTS)
                        throw new InvalidOperationException($"RegisterClassExW failed (error {error}).");
                }
            }
            s_classRegistered = true;
        }
    }

    static IntPtr StaticWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_TRAY_CALLBACK)
        {
            Win32TrayHost? host;
            lock (s_gate) s_hosts.TryGetValue(hwnd, out host);
            if (host is not null)
            {
                try
                {
                    host.HandleCallback((uint)((long)lParam & 0xFFFF));
                }
                catch (Exception ex)
                {
                    AppLog.Warn("Tray callback failed: " + ex.Message);
                }
            }
            return IntPtr.Zero;
        }
        if (s_taskbarCreatedMessage != 0 && msg == s_taskbarCreatedMessage)
        {
            Win32TrayHost[] hosts;
            lock (s_gate) hosts = [.. s_hosts.Values];
            foreach (Win32TrayHost host in hosts) host.ReAdd();
            return IntPtr.Zero;
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    void HandleCallback(uint mouseMessage)
    {
        if (_disposed) return;
        switch (mouseMessage)
        {
            case WM_LBUTTONUP:
                LeftClicked?.Invoke();
                break;
            case WM_RBUTTONUP:
            case WM_CONTEXTMENU:
                MenuRequested?.Invoke();
                break;
        }
    }

    void Add()
    {
        if (_disposed || _added) return;
        NOTIFYICONDATAW data = CreateData();
        _added = Shell_NotifyIconW(NIM_ADD, &data);
    }

    void Modify()
    {
        if (_disposed || !_added) return;
        NOTIFYICONDATAW data = CreateData();
        Shell_NotifyIconW(NIM_MODIFY, &data);
    }

    void ReAdd()
    {
        if (_disposed) return;
        _added = false;
        Add();
    }

    NOTIFYICONDATAW CreateData()
    {
        NOTIFYICONDATAW data = default;
        data.cbSize = (uint)sizeof(NOTIFYICONDATAW);
        data.hWnd = _hwnd;
        data.uID = IconId;
        data.uFlags = NIF_MESSAGE | NIF_TIP | (_hIcon != IntPtr.Zero ? NIF_ICON : 0);
        data.uCallbackMessage = WM_TRAY_CALLBACK;
        data.hIcon = _hIcon;
        CopyText(data.szTip, 128, _toolTip);
        return data;
    }

    static void CopyText(char* destination, int capacity, string text)
    {
        if (capacity <= 0) return;
        int length = Math.Min(text.Length, capacity - 1);
        for (int i = 0; i < length; i++) destination[i] = text[i];
        destination[length] = '\0';
    }

    /// <summary>直通 RGBA（自上而下）→ 32 位 DIB（BGRA 自下而上）+ 1 位掩码 → HICON。</summary>
    static IntPtr CreateIconFromRgba(byte[] rgba, int width, int height)
    {
        if (rgba.Length < width * height * 4) return IntPtr.Zero;
        BITMAPINFO info = default;
        info.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
        info.bmiHeader.biWidth = width;
        info.bmiHeader.biHeight = height;
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        info.bmiHeader.biCompression = BI_RGB;
        info.bmiHeader.biSizeImage = (uint)(width * height * 4);
        void* colorBits;
        IntPtr color = CreateDIBSection(IntPtr.Zero, &info, DIB_RGB_COLORS, &colorBits, IntPtr.Zero, 0);
        if (color == IntPtr.Zero || colorBits is null) return IntPtr.Zero;

        int maskStride = ((width + 15) / 16) * 2;
        byte[] maskBits = new byte[maskStride * height];
        byte* dst = (byte*)colorBits;
        for (int row = 0; row < height; row++)
        {
            int srcRow = (height - 1 - row) * width * 4;
            int maskRow = row * maskStride;
            for (int x = 0; x < width; x++)
            {
                int s = srcRow + x * 4;
                *dst++ = rgba[s + 2];
                *dst++ = rgba[s + 1];
                *dst++ = rgba[s];
                *dst++ = rgba[s + 3];
                if (rgba[s + 3] == 0) maskBits[maskRow + (x >> 3)] |= (byte)(0x80 >> (x & 7));
            }
        }

        IntPtr mask = CreateBitmap(width, height, 1, 1, IntPtr.Zero);
        if (mask == IntPtr.Zero)
        {
            DeleteObject(color);
            return IntPtr.Zero;
        }
        fixed (byte* maskPtr = maskBits)
            SetBitmapBits(mask, (uint)maskBits.Length, maskPtr);

        ICONINFO iconInfo = default;
        iconInfo.fIcon = 1;
        iconInfo.hbmMask = mask;
        iconInfo.hbmColor = color;
        IntPtr icon = CreateIconIndirect(&iconInfo);
        DeleteObject(mask);
        DeleteObject(color);
        return icon;
    }
}
