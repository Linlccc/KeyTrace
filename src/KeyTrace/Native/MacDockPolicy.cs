using System.Runtime.InteropServices;

namespace KeyTrace.Native;

/// <summary>macOS Dock 图标策略：窗口可见时按常规应用显示 Dock 图标，关闭到托盘或静默启动时切为配件模式隐藏 Dock 图标。</summary>
static class MacDockPolicy
{
    const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";
    const long RegularPolicy = 0;
    const long AccessoryPolicy = 1;

    [DllImport(ObjCLibrary, EntryPoint = "objc_getClass")]
    static extern nint Class([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjCLibrary, EntryPoint = "sel_registerName")]
    static extern nint Selector([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint Send(nint receiver, nint selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern byte SendLong(nint receiver, nint selector, long value);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern void SendBool(nint receiver, nint selector, byte value);

    /// <summary>恢复 Dock 图标并把应用激活到前台。</summary>
    public static void ShowInDock()
    {
        if (!OperatingSystem.IsMacOS()) return;
        nint app = SharedApplication();
        if (app == 0) return;
        SendLong(app, Selector("setActivationPolicy:"), RegularPolicy);
        SendBool(app, Selector("activateIgnoringOtherApps:"), 1);
    }

    /// <summary>切换到配件模式，隐藏 Dock 图标（窗口与托盘继续工作）。</summary>
    public static void HideFromDock()
    {
        if (!OperatingSystem.IsMacOS()) return;
        nint app = SharedApplication();
        if (app == 0) return;
        SendLong(app, Selector("setActivationPolicy:"), AccessoryPolicy);
    }

    static nint SharedApplication()
    {
        nint cls = Class("NSApplication");
        return cls == 0 ? 0 : Send(cls, Selector("sharedApplication"));
    }
}
