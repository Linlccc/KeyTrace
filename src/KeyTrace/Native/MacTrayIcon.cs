using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AwAUI.Graphics;
using AwAUI.Platform;
using KeyTrace.Services;

namespace KeyTrace.Native;

/// <summary>
/// macOS 状态栏图标：直接创建 NSStatusItem 并在 NSApplication 完成启动后再挂载，图像由 <see cref="AppIconFactory"/> 的像素位图生成；
/// 点击事件通过 AwAUI <see cref="TrayIcon.Clicked"/> 事件交给 <see cref="TrayService"/> 订阅，不依赖 AwAUI 内置的 macOS 托盘实现。
/// </summary>
public sealed class MacStatusTrayIcon : TrayIcon
{
    const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";
    const string CoreGraphicsLibrary = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    [StructLayout(LayoutKind.Sequential)]
    struct NSSize(double width, double height)
    {
        public double Width = width;
        public double Height = height;
    }

    static readonly object s_instanceGate = new();
    static readonly Dictionary<nint, MacStatusTrayIcon> s_instances = [];
    static readonly object s_classGate = new();
    static readonly Dictionary<string, nint> s_selectors = new(StringComparer.Ordinal);
    static readonly nint s_imageReleaseCallback = GetImageReleaseCallback();

    nint _target;
    nint _statusBar;
    nint _statusItem;
    nint _button;
    Bitmap? _icon;
    byte[]? _rgba;
    int _pixelWidth;
    int _pixelHeight;
    string? _tooltip;
    bool _hasImage;
    bool _visible = true;
    bool _nativeCreated;
    bool _disposed;

    public override Bitmap? Icon
    {
        get => _icon;
        set
        {
            if (_disposed) return;
            _icon = value;
            if (value is null || value.IsDisposed)
            {
                _rgba = null;
                _pixelWidth = 0;
                _pixelHeight = 0;
            }
            else
            {
                _rgba = value.ToRgbaUnpremultiplied();
                _pixelWidth = value.Width;
                _pixelHeight = value.Height;
            }
            ApplyIconImage();
        }
    }

    /// <summary>是否作为模板图像显示：由系统按菜单栏明暗着色。在设置 <see cref="Icon"/> 之前赋值。</summary>
    public bool IsTemplate { get; set; }

    public override string? ToolTip
    {
        get => _tooltip;
        set
        {
            if (_disposed) return;
            _tooltip = value;
            ApplyTooltip();
        }
    }

    public override NativeMenu? Menu { get; set; }

    public override bool IsVisible
    {
        get => _visible;
        set
        {
            if (_disposed || _visible == value) return;
            _visible = value;
            if (_statusItem != 0 && RespondsToSelector(_statusItem, "setVisible:"))
                MsgVoidByte(_statusItem, Sel("setVisible:"), value ? (byte)1 : (byte)0);
        }
    }

    public MacStatusTrayIcon()
    {
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException("macOS status item is only available on macOS.");
        nint cls = EnsureTargetClass();
        _target = Msg(Msg(cls, Sel("alloc")), Sel("init"));
        if (_target == 0) throw new InvalidOperationException("Failed to create macOS tray target.");
        lock (s_instanceGate) s_instances[_target] = this;
        ObserveAppLaunch();
        if (IsAppRunning()) CreateNativeItem();
    }

    void ObserveAppLaunch()
    {
        nint center = Msg(Class("NSNotificationCenter"), Sel("defaultCenter"));
        if (center == 0) return;
        nint name = NewNSString("NSApplicationDidFinishLaunchingNotification");
        MsgVoid(center, Sel("addObserver:selector:name:object:"), _target, Sel("awAppDidFinishLaunching:"), name, 0);
        Release(name);
    }

    void HandleAppDidFinishLaunching()
    {
        if (_disposed) return;
        if (_nativeCreated) RebuildNativeItem();
        else CreateNativeItem();
    }

    void CreateNativeItem()
    {
        if (_disposed || _nativeCreated) return;
        nint statusBar = Msg(Class("NSStatusBar"), Sel("systemStatusBar"));
        if (statusBar == 0)
        {
            AppLog.Warn("macOS status bar unavailable.");
            return;
        }
        nint item = MsgDouble(statusBar, Sel("statusItemWithLength:"), -1.0);
        if (item == 0)
        {
            AppLog.Warn("macOS status item creation failed.");
            return;
        }
        item = Msg(item, Sel("retain"));
        nint button = Msg(item, Sel("button"));
        if (button == 0)
        {
            AppLog.Warn("macOS status item button unavailable.");
            Release(item);
            return;
        }
        _statusBar = statusBar;
        _statusItem = item;
        _button = button;
        _nativeCreated = true;
        MsgVoidLong(button, Sel("setImagePosition:"), 1);
        MsgVoidULong(button, Sel("sendActionOn:"), 4UL);
        MsgVoid(button, Sel("setTarget:"), _target);
        MsgVoid(button, Sel("setAction:"), Sel("awTrayClicked:"));
        ApplyTooltip();
        ApplyIconImage();
        // 显式切一次可见状态，促使 macOS 26 的场景化状态项重新插入菜单栏
        if (RespondsToSelector(item, "setVisible:"))
        {
            MsgVoidByte(item, Sel("setVisible:"), 0);
            if (_visible) MsgVoidByte(item, Sel("setVisible:"), 1);
        }
        AppLog.Info($"macOS status item created (image={_hasImage}, visible={_visible}).");
    }

    void RebuildNativeItem()
    {
        RemoveNativeItem();
        CreateNativeItem();
    }

    void RemoveNativeItem()
    {
        if (_button != 0)
        {
            MsgVoid(_button, Sel("setAction:"), 0);
            MsgVoid(_button, Sel("setTarget:"), 0);
            _button = 0;
        }
        if (_statusItem != 0)
        {
            if (_statusBar != 0) MsgVoid(_statusBar, Sel("removeStatusItem:"), _statusItem);
            Release(_statusItem);
            _statusItem = 0;
            _statusBar = 0;
        }
        _nativeCreated = false;
    }

    void ApplyIconImage()
    {
        if (_button == 0) return;
        if (_rgba is null || _pixelWidth <= 0 || _pixelHeight <= 0)
        {
            MsgVoid(_button, Sel("setImage:"), 0);
            SetTitle("");
            MsgVoidLong(_button, Sel("setImagePosition:"), 1);
            _hasImage = false;
            return;
        }
        const int targetPixels = 32;
        byte[] pixels = ResizeNearest(_rgba, _pixelWidth, _pixelHeight, targetPixels, targetPixels);
        nint image = CreateImage(pixels, targetPixels, targetPixels, 16.0);
        if (image == 0)
        {
            _hasImage = false;
            AppLog.Warn("macOS status item image creation failed; falling back to KT title.");
            SetTitle("KT");
            MsgVoidLong(_button, Sel("setImagePosition:"), 2);
            return;
        }
        MsgVoidByte(image, Sel("setTemplate:"), IsTemplate ? (byte)1 : (byte)0);
        MsgVoid(_button, Sel("setImage:"), image);
        SetTitle("");
        MsgVoidLong(_button, Sel("setImagePosition:"), 1);
        Release(image);
        _hasImage = true;
    }

    void ApplyTooltip()
    {
        if (_button == 0) return;
        nint text = _tooltip is null ? 0 : NewNSString(_tooltip);
        MsgVoid(_button, Sel("setToolTip:"), text);
        if (text != 0) Release(text);
    }

    void SetTitle(string title)
    {
        if (_button == 0) return;
        nint text = NewNSString(title);
        MsgVoid(_button, Sel("setTitle:"), text);
        Release(text);
    }

    void RaiseClicked()
    {
        if (_disposed) return;
        try
        {
            OnClicked();
        }
        catch (Exception ex)
        {
            AppLog.Warn("macOS tray click handler failed: " + ex.Message);
        }
    }

    public override void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_target != 0)
        {
            lock (s_instanceGate) s_instances.Remove(_target);
            nint center = Msg(Class("NSNotificationCenter"), Sel("defaultCenter"));
            if (center != 0) MsgVoid(center, Sel("removeObserver:"), _target);
        }
        RemoveNativeItem();
        if (_target != 0)
        {
            Release(_target);
            _target = 0;
        }
        _icon = null;
        _rgba = null;
    }

    static nint CreateImage(byte[] rgba, int width, int height, double points)
    {
        int rowBytes = width * 4;
        int length = rowBytes * height;
        if (length <= 0 || rgba.Length < length) return 0;
        nint buffer = Marshal.AllocHGlobal(length);
        Marshal.Copy(rgba, 0, buffer, length);
        nint provider = CGDataProviderCreateWithData(0, buffer, (nuint)length, s_imageReleaseCallback);
        if (provider == 0)
        {
            Marshal.FreeHGlobal(buffer);
            return 0;
        }
        nint colorSpace = CGColorSpaceCreateDeviceRGB();
        nint cgImage = 0;
        if (colorSpace != 0)
        {
            cgImage = CGImageCreate((nuint)width, (nuint)height, (nuint)8, (nuint)32, (nuint)rowBytes, colorSpace, 1u, provider, 0, 0, 0);
            CGColorSpaceRelease(colorSpace);
        }
        CGDataProviderRelease(provider);
        if (cgImage == 0) return 0;
        nint image = MsgSize(Msg(Class("NSImage"), Sel("alloc")), Sel("initWithCGImage:size:"), cgImage, new NSSize(points, points));
        CGImageRelease(cgImage);
        return image;
    }

    static byte[] ResizeNearest(byte[] source, int sourceWidth, int sourceHeight, int width, int height)
    {
        if (sourceWidth == width && sourceHeight == height) return source;
        byte[] result = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            int sy = Math.Min(sourceHeight - 1, y * sourceHeight / height);
            for (int x = 0; x < width; x++)
            {
                int sx = Math.Min(sourceWidth - 1, x * sourceWidth / width);
                int si = (sy * sourceWidth + sx) * 4;
                int di = (y * width + x) * 4;
                result[di] = source[si];
                result[di + 1] = source[si + 1];
                result[di + 2] = source[si + 2];
                result[di + 3] = source[si + 3];
            }
        }
        return result;
    }

    static nint NewNSString(string value)
    {
        return MsgUtf8(Msg(Class("NSString"), Sel("alloc")), Sel("initWithUTF8String:"), value);
    }

    static bool IsAppRunning()
    {
        nint app = Msg(Class("NSApplication"), Sel("sharedApplication"));
        return app != 0 && MsgByte(app, Sel("isRunning")) != 0;
    }

    static bool RespondsToSelector(nint target, string selector)
    {
        return MsgByte(target, Sel("respondsToSelector:"), Sel(selector)) != 0;
    }

    static nint EnsureTargetClass()
    {
        lock (s_classGate)
        {
            nint existing = objc_getClass("KeyTraceTrayTarget");
            if (existing != 0) return existing;
            nint cls = objc_allocateClassPair(Class("NSObject"), "KeyTraceTrayTarget", 0);
            if (cls == 0) return Class("KeyTraceTrayTarget");
            class_addMethod(cls, Sel("awTrayClicked:"), ClickImplementation(), "v@:@");
            class_addMethod(cls, Sel("awAppDidFinishLaunching:"), FinishedLaunchingImplementation(), "v@:@");
            objc_registerClassPair(cls);
            return cls;
        }
    }

    static unsafe nint ClickImplementation()
        => (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnTrayClicked;

    static unsafe nint FinishedLaunchingImplementation()
        => (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnAppDidFinishLaunching;

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    static void OnTrayClicked(nint target, nint selector, nint sender)
    {
        MacStatusTrayIcon? icon;
        lock (s_instanceGate) s_instances.TryGetValue(target, out icon);
        icon?.RaiseClicked();
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    static void OnAppDidFinishLaunching(nint target, nint selector, nint notification)
    {
        MacStatusTrayIcon? icon;
        lock (s_instanceGate) s_instances.TryGetValue(target, out icon);
        if (icon is null) return;
        try
        {
            icon.HandleAppDidFinishLaunching();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Creating macOS status item failed: " + ex.Message);
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    static void ReleaseImageBuffer(nint info, nint data, nuint size)
    {
        if (data != 0) Marshal.FreeHGlobal(data);
    }

    static unsafe nint GetImageReleaseCallback()
        => (nint)(delegate* unmanaged[Cdecl]<nint, nint, nuint, void>)&ReleaseImageBuffer;

    static nint Class(string name)
    {
        nint cls = objc_getClass(name);
        if (cls == 0) throw new InvalidOperationException("Objective-C class '" + name + "' not found.");
        return cls;
    }

    static nint Sel(string name)
    {
        lock (s_selectors)
        {
            if (s_selectors.TryGetValue(name, out nint selector)) return selector;
            selector = sel_registerName(name);
            s_selectors[name] = selector;
            return selector;
        }
    }

    static nint Release(nint obj)
    {
        if (obj == 0) return 0;
        MsgVoid(obj, Sel("release"));
        return 0;
    }

    [DllImport(ObjCLibrary)]
    static extern nint objc_getClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjCLibrary)]
    static extern nint sel_registerName([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjCLibrary)]
    static extern nint objc_allocateClassPair(nint superclass, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, nuint extraBytes);

    [DllImport(ObjCLibrary)]
    static extern void objc_registerClassPair(nint cls);

    [DllImport(ObjCLibrary)]
    static extern byte class_addMethod(nint cls, nint selector, nint implementation, [MarshalAs(UnmanagedType.LPUTF8Str)] string types);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint Msg(nint self, nint selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint MsgUtf8(nint self, nint selector, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint MsgDouble(nint self, nint selector, double value);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern nint MsgSize(nint self, nint selector, nint a, NSSize size);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern byte MsgByte(nint self, nint selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern byte MsgByte(nint self, nint selector, nint a);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern void MsgVoid(nint self, nint selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern void MsgVoid(nint self, nint selector, nint a);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern void MsgVoidByte(nint self, nint selector, byte value);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern void MsgVoidLong(nint self, nint selector, long value);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern void MsgVoidULong(nint self, nint selector, ulong value);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    static extern void MsgVoid(nint self, nint selector, nint a, nint b, nint c, nint d);

    [DllImport(CoreGraphicsLibrary)]
    static extern nint CGColorSpaceCreateDeviceRGB();

    [DllImport(CoreGraphicsLibrary)]
    static extern void CGColorSpaceRelease(nint colorSpace);

    [DllImport(CoreGraphicsLibrary)]
    static extern nint CGDataProviderCreateWithData(nint info, nint data, nuint size, nint releaseCallback);

    [DllImport(CoreGraphicsLibrary)]
    static extern void CGDataProviderRelease(nint provider);

    [DllImport(CoreGraphicsLibrary)]
    static extern nint CGImageCreate(nuint width, nuint height, nuint bitsPerComponent, nuint bitsPerPixel, nuint bytesPerRow, nint colorSpace, uint bitmapInfo, nint provider, nint decode, byte shouldInterpolate, int intent);

    [DllImport(CoreGraphicsLibrary)]
    static extern void CGImageRelease(nint image);
}
