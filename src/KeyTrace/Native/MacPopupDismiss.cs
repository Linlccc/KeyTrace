using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KeyTrace.Services;

namespace KeyTrace.Native;

/// <summary>
/// macOS 弹出窗口的“点击外部即关闭”监听。AwAUI 在 macOS 上只在整个应用切换激活状态时触发 <c>Window.Deactivated</c>，
/// 点击本应用的其他窗口，或应用本来就没有激活时都收不到，因此直接监听窗口失去键盘焦点与其他应用中的鼠标按下。
/// </summary>
sealed class MacPopupDismiss : IDisposable
{
    const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";
    const string SystemLibrary = "/usr/lib/libSystem.B.dylib";

    /// <summary>左键、右键与其他键按下的事件掩码。</summary>
    const ulong MouseDownMask = (1UL << 1) | (1UL << 3) | (1UL << 25);

    const int BlockIsGlobal = 1 << 28;

    [StructLayout(LayoutKind.Sequential)]
    struct BlockLiteral
    {
        public nint Isa;
        public int Flags;
        public int Reserved;
        public nint Invoke;
        public nint Descriptor;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BlockDescriptor
    {
        public nuint Reserved;
        public nuint Size;
    }

    // 两个 block 都不捕获变量，整个进程共用一份；当前监听者通过静态字段传递
    static nint s_clickBlock;
    static nint s_resignBlock;
    static MacPopupDismiss? s_current;

    readonly Action _clickedOutside;
    readonly Action _lostFocus;
    nint _mouseMonitor;
    nint _resignObserver;

    MacPopupDismiss(Action clickedOutside, Action lostFocus)
    {
        _clickedOutside = clickedOutside;
        _lostFocus = lostFocus;
    }

    /// <summary>开始监听；同一时间只有一个监听者。回调在主线程触发。</summary>
    public static MacPopupDismiss Watch(nint nsWindow, Action clickedOutside, Action lostFocus)
    {
        s_current?.Dispose();
        EnsureBlocks();
        MacPopupDismiss watcher = new(clickedOutside, lostFocus);
        s_current = watcher;
        // 仅监听鼠标按下，不需要辅助功能权限
        watcher._mouseMonitor = Retain(SendMonitor(Class("NSEvent"), Selector("addGlobalMonitorForEventsMatchingMask:handler:"), MouseDownMask, s_clickBlock));
        nint name = SendUtf8(Send(Class("NSString"), Selector("alloc")), Selector("initWithUTF8String:"), "NSWindowDidResignKeyNotification");
        watcher._resignObserver = Retain(SendObserver(NotificationCenter(), Selector("addObserverForName:object:queue:usingBlock:"), name, nsWindow, 0, s_resignBlock));
        Send(name, Selector("release"));
        return watcher;
    }

    public void Dispose()
    {
        if (ReferenceEquals(s_current, this)) s_current = null;
        if (_mouseMonitor != 0)
        {
            Send(Class("NSEvent"), Selector("removeMonitor:"), _mouseMonitor);
            Send(_mouseMonitor, Selector("release"));
            _mouseMonitor = 0;
        }
        if (_resignObserver != 0)
        {
            Send(NotificationCenter(), Selector("removeObserver:"), _resignObserver);
            Send(_resignObserver, Selector("release"));
            _resignObserver = 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void OnMouseDown(nint block, nint nsEvent) => Raise(s_current?._clickedOutside);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void OnResignKey(nint block, nint notification) => Raise(s_current?._lostFocus);

    static void Raise(Action? action)
    {
        try
        {
            action?.Invoke();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Dismissing popup failed: " + ex.Message);
        }
    }

    static unsafe void EnsureBlocks()
    {
        if (s_clickBlock != 0) return;
        s_clickBlock = CreateBlock((nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnMouseDown);
        s_resignBlock = CreateBlock((nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnResignKey);
    }

    static unsafe nint CreateBlock(nint invoke)
    {
        BlockDescriptor* descriptor = (BlockDescriptor*)NativeMemory.AllocZeroed((nuint)sizeof(BlockDescriptor));
        descriptor->Size = (nuint)sizeof(BlockLiteral);
        BlockLiteral* block = (BlockLiteral*)NativeMemory.AllocZeroed((nuint)sizeof(BlockLiteral));
        block->Isa = NativeLibrary.GetExport(NativeLibrary.Load(SystemLibrary), "_NSConcreteGlobalBlock");
        block->Flags = BlockIsGlobal;
        block->Invoke = invoke;
        block->Descriptor = (nint)descriptor;
        return (nint)block;
    }

    static nint NotificationCenter() => Send(Class("NSNotificationCenter"), Selector("defaultCenter"));

    static nint Retain(nint obj) => obj == 0 ? 0 : Send(obj, Selector("retain"));

    [DllImport(ObjCLibrary, EntryPoint = "objc_getClass")]
    static extern nint Class([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjCLibrary, EntryPoint = "sel_registerName")]
    static extern nint Selector([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint Send(nint receiver, nint selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint Send(nint receiver, nint selector, nint argument);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint SendUtf8(nint receiver, nint selector, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint SendMonitor(nint receiver, nint selector, ulong mask, nint block);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint SendObserver(nint receiver, nint selector, nint name, nint target, nint queue, nint block);
}
