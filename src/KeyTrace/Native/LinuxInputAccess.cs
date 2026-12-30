using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using KeyTrace.Services;

namespace KeyTrace.Native;

public enum InputGrantResult
{
    Granted,
    Cancelled,
    Unavailable,
    Failed,
}

/// <summary>
/// Linux 输入设备读取权限。X11 会话通过 XRecord 监听，不需要权限；Wayland 会话由 libinput 直接读取
/// <c>/dev/input/event*</c>，普通用户默认无权读取，由安装包附带的脚本经 pkexec 写入 udev 规则授权。
/// </summary>
static class LinuxInputAccess
{
    /// <summary>安装包中的授权脚本；路径与 polkit 策略中的 exec.path 一致。</summary>
    const string HelperPath = "/usr/lib/keytrace/input-access";
    const string DeviceList = "/proc/bus/input/devices";
    const int ReadOk = 4;

    [DllImport("libc", EntryPoint = "access")]
    static extern int Access([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int mode);

    /// <summary>输入设备及其类别；同一设备可以既是键盘又是鼠标（如无线接收器）。</summary>
    internal readonly record struct InputDevice(string Path, bool Keyboard, bool Mouse);

    /// <summary>当前会话是否需要授权；判断条件与 libuiohook 选择 Wayland 后端的条件一致。</summary>
    public static bool IsRequired { get; } = OperatingSystem.IsLinux() && IsWaylandSession(
        Environment.GetEnvironmentVariable("XDG_SESSION_TYPE"), Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));

    internal static bool IsWaylandSession(string? sessionType, string? waylandDisplay)
        => string.Equals(sessionType, "wayland", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(waylandDisplay);

    public static bool HasAccess()
    {
        try
        {
            return CanRead(ParseDevices(File.ReadAllText(DeviceList)), static path => Access(path, ReadOk) == 0);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 读不到设备列表时交给钩子启动流程报告错误
            return true;
        }
    }

    /// <summary>键盘与鼠标各至少有一个设备可读才算已授权；系统中没有的类别不作要求。</summary>
    internal static bool CanRead(IReadOnlyList<InputDevice> devices, Func<string, bool> readable)
    {
        bool keyboard = false, mouse = false, keyboardOk = false, mouseOk = false;
        foreach (InputDevice device in devices)
        {
            keyboard |= device.Keyboard;
            mouse |= device.Mouse;
            if (!readable(device.Path)) continue;
            keyboardOk |= device.Keyboard;
            mouseOk |= device.Mouse;
        }
        return (!keyboard || keyboardOk) && (!mouse || mouseOk);
    }

    /// <summary>解析 /proc/bus/input/devices；手柄默认就对登录用户开放，不能作为已授权的依据，需要排除。</summary>
    internal static List<InputDevice> ParseDevices(string text)
    {
        List<InputDevice> devices = [];
        foreach (string line in text.Split('\n'))
        {
            const string prefix = "H: Handlers=";
            if (!line.StartsWith(prefix, StringComparison.Ordinal)) continue;
            string[] handlers = line[prefix.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string? node = handlers.FirstOrDefault(static h => IsNumbered(h, "event"));
            bool keyboard = handlers.Contains("kbd");
            bool mouse = handlers.Any(static h => IsNumbered(h, "mouse"));
            if (node is null || !(keyboard || mouse) || handlers.Any(static h => IsNumbered(h, "js"))) continue;
            devices.Add(new InputDevice("/dev/input/" + node, keyboard, mouse));
        }
        return devices;
    }

    static bool IsNumbered(string handler, string prefix)
        => handler.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(handler.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out _);

    /// <summary>弹出系统密码框并授权，立即生效，无需重新登录。</summary>
    public static async Task<InputGrantResult> GrantAsync()
    {
        if (!File.Exists(HelperPath)) return InputGrantResult.Unavailable;
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo
            {
                FileName = "pkexec",
                ArgumentList = { HelperPath, "grant" },
                UseShellExecute = false,
            });
            if (process is null) return InputGrantResult.Failed;
            await process.WaitForExitAsync();
            if (process.ExitCode == 0) return InputGrantResult.Granted;
            AppLog.Warn($"Granting input access failed: pkexec exited with {process.ExitCode}.");
            // 126：用户关闭了密码框
            return process.ExitCode == 126 ? InputGrantResult.Cancelled : InputGrantResult.Failed;
        }
        catch (Exception ex)
        {
            AppLog.Warn("Granting input access failed: " + ex.Message);
            return InputGrantResult.Failed;
        }
    }
}
