using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KeyTraceNext.Native;

/// <summary>平台输入监听权限检查（macOS 需要“辅助功能”权限）。</summary>
public static class PlatformPermission
{
    const string ApplicationServices = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";

    [DllImport(ApplicationServices)]
    static extern bool AXIsProcessTrusted();

    public static bool HasHookPermission()
    {
        if (!OperatingSystem.IsMacOS()) return true;
        try
        {
            return AXIsProcessTrusted();
        }
        catch
        {
            return true;
        }
    }
}
