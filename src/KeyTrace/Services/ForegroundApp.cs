using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KeyTrace.Services;

/// <summary>读取当前前台窗口的进程名（仅 Windows；短 TTL 缓存，用于“排除应用”隐私暂停判断）。</summary>
public static class ForegroundApp
{
    const int CacheTtlMs = 180;
    static readonly object s_gate = new();
    static string? s_cachedName;
    static long s_cachedAt = long.MinValue / 2;

    /// <summary>当前平台是否支持读取前台应用（AwAUI 暂无跨平台前台应用服务，目前仅 Windows 实现）。</summary>
    public static bool IsSupported => OperatingSystem.IsWindows();

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    /// <summary>返回前台窗口所属进程名（形如 “notepad.exe”）；无法获取时返回 null。</summary>
    public static string? GetForegroundProcessName()
    {
        lock (s_gate)
        {
            long now = Environment.TickCount64;
            if (now - s_cachedAt < CacheTtlMs) return s_cachedName;
            s_cachedName = Resolve();
            s_cachedAt = now;
            return s_cachedName;
        }
    }

    public static void InvalidateCache()
    {
        lock (s_gate) s_cachedAt = long.MinValue / 2;
    }

    static string? Resolve()
    {
        if (!IsSupported) return null;
        try
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return null;
            _ = GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0) return null;
            using Process process = Process.GetProcessById((int)pid);
            string name = process.ProcessName;
            if (string.IsNullOrEmpty(name)) return null;
            return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : name + ".exe";
        }
        catch
        {
            return null;
        }
    }
}
