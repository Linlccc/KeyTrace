using System.Diagnostics;
using KeyTrace.Services;
using SharpHook.Providers;

namespace KeyTrace.Native;

/// <summary>平台输入监听权限：macOS 需要“辅助功能”权限，Linux 的 Wayland 会话需要读取输入设备的权限。</summary>
public static class PlatformPermission
{
    /// <summary>缺少权限时展示的提示文案。</summary>
    public static string HookPermissionMessage => OperatingSystem.IsLinux()
        ? "Wayland 会话默认不允许应用读取键盘和鼠标，授权后才能记录"
        : "需要在系统设置的“隐私与安全性 → 辅助功能”中允许 KeyTrace 后才能记录";

    /// <summary>检查是否拥有输入监听权限；不会弹出系统授权提示。</summary>
    public static bool HasHookPermission()
    {
        if (LinuxInputAccess.IsRequired) return LinuxInputAccess.HasAccess();
        if (!OperatingSystem.IsMacOS()) return true;
        try
        {
            return UioHookProvider.Instance.IsAxApiEnabled(false);
        }
        catch
        {
            // 原生库异常时交给全局钩子启动流程报告错误
            return true;
        }
    }

    /// <summary>检查输入监听权限；缺少权限时在 macOS 上弹出系统授权提示。</summary>
    public static bool RequestHookPermission()
    {
        if (!OperatingSystem.IsMacOS()) return HasHookPermission();
        try
        {
            return UioHookProvider.Instance.IsAxApiEnabled(true);
        }
        catch
        {
            return HasHookPermission();
        }
    }

    /// <summary>打开系统设置中的“辅助功能”权限页面（仅 macOS）。</summary>
    public static void OpenHookSettings()
    {
        if (!OperatingSystem.IsMacOS()) return;
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "open",
                ArgumentList = { "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility" },
                UseShellExecute = false,
            });
        }
        catch (Exception ex)
        {
            AppLog.Warn("Opening accessibility settings failed: " + ex.Message);
        }
    }
}
