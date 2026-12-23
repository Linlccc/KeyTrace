using System.Diagnostics;
using KeyTrace.Services;
using SharpHook.Providers;

namespace KeyTrace.Native;

/// <summary>平台输入监听权限（macOS 需要“辅助功能”权限；检查与弹窗授权由 SharpHook 跨平台接口提供）。</summary>
public static class PlatformPermission
{
    /// <summary>缺少辅助功能权限时展示的提示文案。</summary>
    public const string HookPermissionMessage = "需要在系统设置的“隐私与安全性 → 辅助功能”中允许 KeyTrace 后才能记录";

    /// <summary>当前平台是否需要显式授予输入监听权限（仅 macOS）。</summary>
    public static bool IsRequired => OperatingSystem.IsMacOS();

    /// <summary>检查是否拥有输入监听权限；不会弹出系统授权提示。</summary>
    public static bool HasHookPermission()
    {
        if (!IsRequired) return true;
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

    /// <summary>检查输入监听权限；缺少权限时在 macOS 上弹出系统授权提示。非 macOS 始终返回 true。</summary>
    public static bool RequestHookPermission()
    {
        if (!IsRequired) return true;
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
        if (!IsRequired) return;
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
