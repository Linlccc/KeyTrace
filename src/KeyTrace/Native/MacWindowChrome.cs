using System.Runtime.InteropServices;
using AwAUI.Platform;
using AwAUI.UI;

namespace KeyTrace.Native;

/// <summary>macOS 自绘标题栏：隐藏系统交通灯，由像素窗控接管最小化 / 缩放 / 关闭。</summary>
static class MacWindowChrome
{
    const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint SendWindowButton(nint receiver, nint selector, nint index);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern void SendBool(nint receiver, nint selector, byte value);

    [DllImport(ObjCLibrary, EntryPoint = "sel_registerName")]
    static extern nint Selector(string name);

    public static void HideTrafficLights(Window? window)
    {
        if (!OperatingSystem.IsMacOS() || window is null) return;
        PlatformHandle? platformHandle = window.TryGetPlatformHandle();
        if (platformHandle is not { IsValid: true } handle) return;
        if (!string.Equals(handle.HandleDescriptor, "NSWindow", StringComparison.Ordinal)) return;
        nint standardButton = Selector("standardWindowButton:");
        nint setHidden = Selector("setHidden:");
        for (nint index = 0; index <= 2; index++)
        {
            nint button = SendWindowButton(handle.Handle, standardButton, index);
            if (button != 0) SendBool(button, setHidden, 1);
        }
    }
}
