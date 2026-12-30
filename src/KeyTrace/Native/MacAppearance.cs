using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AwAUI.Platform;
using KeyTrace.Services;

namespace KeyTrace.Native;

/// <summary>
/// macOS 系统深浅色偏好：用 KVO 观察 <c>NSApplication.effectiveAppearance</c>。
/// AwAUI 0.3.32 依赖的 <c>NSApplicationDidChangeEffectiveAppearanceNotification</c> 在 AppKit 中没有导出，窗口上因此取不到系统外观偏好。
/// </summary>
sealed class MacAppearance : IAppearancePreference
{
    const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";

    /// <summary>进程内只注册一个观察者，存续到进程结束。</summary>
    static MacAppearance? s_instance;

    readonly nint _app;

    public bool PrefersDark { get; private set; }

    public event Action<bool>? PrefersDarkChanged;

    MacAppearance(nint app) => _app = app;

    /// <summary>开始观察并返回共享实例，须在主线程调用。</summary>
    public static MacAppearance Observe()
    {
        if (s_instance is not null) return s_instance;
        MacAppearance appearance = new(Send(Class("NSApplication"), Selector("sharedApplication")));
        appearance.PrefersDark = appearance.ReadPrefersDark();
        s_instance = appearance;

        nint observer = Send(Send(CreateObserverClass(), Selector("alloc")), Selector("init"));
        nint keyPath = SendUtf8(Send(Class("NSString"), Selector("alloc")), Selector("initWithUTF8String:"), "effectiveAppearance");
        SendObserve(appearance._app, Selector("addObserver:forKeyPath:options:context:"), observer, keyPath, 0, 0);
        Send(keyPath, Selector("release"));
        return appearance;
    }

    void Refresh()
    {
        bool dark = ReadPrefersDark();
        if (dark == PrefersDark) return;
        PrefersDark = dark;
        PrefersDarkChanged?.Invoke(dark);
    }

    bool ReadPrefersDark()
    {
        nint name = Send(Send(_app, Selector("effectiveAppearance")), Selector("name"));
        string? text = name == 0 ? null : Marshal.PtrToStringUTF8(Send(name, Selector("UTF8String")));
        return text?.Contains("Dark", StringComparison.Ordinal) == true;
    }

    static unsafe nint CreateObserverClass()
    {
        nint cls = AllocateClass(Class("NSObject"), "KeyTraceAppearanceObserver", 0);
        AddMethod(cls, Selector("observeValueForKeyPath:ofObject:change:context:"),
            (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, nint, nint, nint, void>)&OnValueChanged, "v@:@@@^v");
        RegisterClass(cls);
        return cls;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void OnValueChanged(nint self, nint selector, nint keyPath, nint target, nint change, nint context)
    {
        try
        {
            s_instance?.Refresh();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Applying system appearance failed: " + ex.Message);
        }
    }

    [DllImport(ObjCLibrary, EntryPoint = "objc_getClass")]
    static extern nint Class([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjCLibrary, EntryPoint = "sel_registerName")]
    static extern nint Selector([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjCLibrary, EntryPoint = "objc_allocateClassPair")]
    static extern nint AllocateClass(nint superclass, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, nuint extraBytes);

    [DllImport(ObjCLibrary, EntryPoint = "objc_registerClassPair")]
    static extern void RegisterClass(nint cls);

    [DllImport(ObjCLibrary, EntryPoint = "class_addMethod")]
    static extern byte AddMethod(nint cls, nint selector, nint implementation, [MarshalAs(UnmanagedType.LPUTF8Str)] string types);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint Send(nint receiver, nint selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint SendUtf8(nint receiver, nint selector, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern void SendObserve(nint receiver, nint selector, nint observer, nint keyPath, nuint options, nint context);
}
