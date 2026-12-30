using System;
using System.Globalization;
using System.IO;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Headless;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.UI;
using KeyTrace.Models;
using KeyTrace.Native;
using KeyTrace.Services;
using KeyTrace.Views;
using SharpHook.Data;

namespace KeyTrace.Preview;

internal static class Program
{
    static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

        string page = Option(args, "--page") ?? "live";
        if (string.Equals(page, "logo", StringComparison.OrdinalIgnoreCase))
            return ExportLogo(args);
        if (string.Equals(page, "iconpack", StringComparison.OrdinalIgnoreCase))
            return ExportIconPack(args);
        bool isTray = string.Equals(page, "tray", StringComparison.OrdinalIgnoreCase);
        bool isLive = string.Equals(page, "live", StringComparison.OrdinalIgnoreCase);
        string theme = (Option(args, "--theme") ?? "light").ToLowerInvariant();
        RangeKind range = ParseRange(Option(args, "--range"));
        int width = IntOption(args, "--width", isTray ? 720 : 1280);
        int height = IntOption(args, "--height", isTray ? 600 : 830);
        int frames = IntOption(args, "--frames", 48);
        string output = Option(args, "--out") ?? $"{page}-{theme}.png";
        bool empty = Has(args, "--empty");
        bool paused = Has(args, "--paused");
        bool noPermission = Has(args, "--no-permission");
        bool opaque = Has(args, "--opaque");
        string? overlay = Option(args, "--overlay")?.ToLowerInvariant();
        string? tab = Option(args, "--tab");
        int scroll = IntOption(args, "--scroll", 0);
        bool switchTheme = Has(args, "--switch-theme");

        var store = new MemoryPreferencesStore();
        store.SetString("theme", theme == "dark" ? "Dark" : "Light");
        int scale = IntOption(args, "--scale", UiScale.Default);
        store.SetInt("uiScale", scale);
        DesktopServices.Preferences = store;
        AppServices.Prefs.Attach(store);

        IStatsSource source = empty ? new NullStatsSource() : new DemoStatsSource();
        AppServices.Configure(source, null, isDemo: true);
        AppServices.SetPauseHandler(p => AppServices.Live.SetPaused(p));
        if (noPermission)
        {
            AppServices.Live.SetStatus(RecordingStatus.NoPermission, PlatformPermission.HookPermissionMessage);
        }
        else
        {
            AppServices.Live.SetStatus(RecordingStatus.Running);
            if (paused) AppServices.Live.SetPaused(true);
        }
        if (!empty || !isTray) AppServices.Live.SeedToday(3421, 1680, 512, 2_180_000);
        AppServices.SetHotkeyState(true, true);
        if (range != RangeKind.Today) AppServices.Range.Select(range);

        var application = new PreviewApplication(isTray ? "tray" : page, opaque);
        var platform = new HeadlessPlatform { DefaultScale = 1, DefaultScrollbarStyle = ScrollbarStyle.Classic };
        if (string.Equals(page, "mouse", StringComparison.OrdinalIgnoreCase) || isLive)
        {
            // 演示双屏布局：主屏 1920×1080、副屏 2560×1440（均按 125% 缩放），指针落在副屏右下方
            platform.HeadlessScreens.SetScreens(
                new Screen("Demo Primary", new Rect(0, 0, 1536, 864), new Rect(0, 0, 1536, 824), 1.25, isPrimary: true),
                new Screen("Demo External", new Rect(1536, -144, 2048, 1152), new Rect(1536, -144, 2048, 1152), 1.25));
            // 演示指针位于第二块显示器；Windows / Linux 原始坐标为物理像素，macOS 为逻辑坐标
            if (OperatingSystem.IsMacOS()) AppServices.Live.UpdatePointer(3036, 676);
            else AppServices.Live.UpdatePointer(3795, 845);
        }
        AppServices.SetScreens(platform.Screens);
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions
        {
            Title = "KeyTrace",
            Size = new Size(width, height),
            Decorations = WindowDecorations.ExtendClientArea,
            CornerPreference = WindowCornerPreference.None,
            BorderColor = Color.Transparent,
        });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        int errorCount = 0;

        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, CreateTextEngine())
        {
            HostConfiguring = host =>
            {
                host.Root.Clock = clock;
                host.Root.Diagnostic += d =>
                {
                    Console.Error.WriteLine(d);
                    if (d.Severity == DiagnosticSeverity.Error) errorCount++;
                };
                AppFonts.Register(host.Root.TextEngine?.Fonts);
            },
        };

        using var session = lifetime.Attach(application, args);
        // 无头窗口没有 Window 宿主，缩放直接设到渲染宿主上
        lifetime.Host!.ContentScale = scale / 100.0;
        for (int i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            if (i == 8 && tab is not null) OpenSettingsTab(window, lifetime.Host.Root.RootElement, tab);
            if (i == 16 && scroll > 0) FindByClass(lifetime.Host.Root.RootElement, "kt-page")?.GetScrollContainer()?.JumpTo(new Point(0, scroll));
            if (isLive && i == 2 && !empty && !paused && !noPermission)
            {
                // 注入演示输入：W/A/S/D + 鼠标左键同时按住，点亮键盘、鼠标、连击、按住与日志
                AppServices.Live.NotifyKeyState(KeyCode.VcW, true);
                AppServices.Live.NotifyKeyState(KeyCode.VcA, true);
                AppServices.Live.NotifyKeyState(KeyCode.VcS, true);
                AppServices.Live.NotifyKeyState(KeyCode.VcD, true);
                AppServices.Live.NotifyMouseButton(MouseButton.Button1, true);
            }
            // 弹层演示：操作说明由快捷键打开，进展通知由一次计数跃升触发
            if (overlay == "help" && i == 6)
                window.SendKey(new RawKeyEvent(RawKeyEventType.Down, PhysicalKey.KeyH, KeyModifiers.None, false, 0, TimeSpan.FromMilliseconds(100)));
            if (overlay == "toast" && i == 24)
            {
                AppServices.Live.SeedToday(12_000, 1680, 512, 2_180_000);
                AppServices.Game.Refresh();
            }
            // 模拟运行中切换主题：渲染后半程切换到相反主题，验证整个窗口随主题即时刷新
            if (switchTheme && i == frames / 2)
                AppServices.Prefs.SetTheme(theme == "dark" ? ThemeMode.Light : ThemeMode.Dark);
        }

        var framebuffer = window.Framebuffer ?? throw new InvalidOperationException("No frame was rendered.");
        string fullOutput = Path.GetFullPath(output);
        Directory.CreateDirectory(Path.GetDirectoryName(fullOutput)!);
        PngCodec.Save(framebuffer, fullOutput);
        Console.WriteLine($"Wrote {fullOutput} ({framebuffer.Width}x{framebuffer.Height} px, page={page}, theme={theme}, range={range}, errors={errorCount})");
        return errorCount == 0 ? 0 : 1;
    }

    /// <summary>打开设置页中的指定栏目。</summary>
    static void OpenSettingsTab(HeadlessWindow window, Element root, string text)
    {
        Element? target = Find(root, e => e.HasClass("kt-option") && e.TextContent.Trim().EndsWith(text, StringComparison.Ordinal));
        if (target is null)
        {
            Console.Error.WriteLine($"Settings tab not found: {text}");
            return;
        }
        target.Focus();
        window.SendKey(new RawKeyEvent(RawKeyEventType.Down, PhysicalKey.Enter, KeyModifiers.None, false, 0, TimeSpan.FromMilliseconds(120)));
        window.SendKey(new RawKeyEvent(RawKeyEventType.Up, PhysicalKey.Enter, KeyModifiers.None, false, 0, TimeSpan.FromMilliseconds(140)));
    }

    static Element? FindByClass(Element root, string className) => Find(root, e => e.HasClass(className));

    static Element? Find(Element root, Func<Element, bool> match)
    {
        if (match(root)) return root;
        foreach (Element child in root.Children)
            if (Find(child, match) is { } found) return found;
        return null;
    }

    static int ExportLogo(string[] args)
    {
        int size = Math.Clamp(IntOption(args, "--size", 512), 16, 1024);
        AppIconState state = (Option(args, "--state") ?? "active").ToLowerInvariant() switch
        {
            "paused" => AppIconState.Paused,
            "warning" => AppIconState.Warning,
            _ => AppIconState.Active,
        };
        bool badge = Has(args, "--badge");
        string output = Path.GetFullPath(Option(args, "--out") ?? "logo.png");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        bool mac = Has(args, "--mac"), template = Has(args, "--template");
        if (template) size = 32;
        using var bitmap = template
            ? AppIconFactory.CreateTemplateTrayIcon(state)
            : Bitmap.FromRgbaUnpremultiplied(mac ? MacAppIcon.Render(size) : AppIconFactory.RenderIconRgba(state, size, badge), new PixelSize(size, size));
        PngCodec.Save(bitmap, output);
        Console.WriteLine($"Wrote {output} ({size}x{size} px, page=logo, state={state}, badge={badge})");
        return 0;
    }

    static int ExportIconPack(string[] args)
    {
        string dir = Path.GetFullPath(Option(args, "--out") ?? ".");
        Directory.CreateDirectory(dir);
        string icoPath = Path.Combine(dir, "keytrace.ico");
        string icnsPath = Path.Combine(dir, "keytrace.icns");
        IconPackWriter.WriteIco(icoPath);
        IconPackWriter.WriteIcns(icnsPath);
        Console.WriteLine($"Wrote {icoPath} and {icnsPath} (page=iconpack)");
        return 0;
    }

    static TextEngine CreateTextEngine()
    {
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        AppFonts.Register(fonts);
        return new DefaultTextEngine(fonts);
    }

    static RangeKind ParseRange(string? arg) => (arg ?? "today").ToLowerInvariant() switch
    {
        "today" => RangeKind.Today,
        "yesterday" => RangeKind.Yesterday,
        "7d" or "last7" => RangeKind.Last7Days,
        "30d" or "last30" => RangeKind.Last30Days,
        "month" or "thismonth" => RangeKind.ThisMonth,
        "custom" => RangeKind.Custom,
        _ => RangeKind.Today,
    };

    static bool Has(string[] args, string flag) => Array.IndexOf(args, flag) >= 0;

    static string? Option(string[] args, string flag)
    {
        int i = Array.IndexOf(args, flag);
        return i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[i + 1] : null;
    }

    static int IntOption(string[] args, string flag, int fallback)
        => Option(args, flag) is { } text && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value is >= 1 and <= 4096
            ? value
            : fallback;
}

internal sealed class PreviewApplication : Application
{
    public PreviewApplication(string page, bool trayOpaque = false)
    {
        InitialPage = page;
        TrayOpaque = trayOpaque;
    }

    public string InitialPage { get; }

    public bool TrayOpaque { get; }

    public override void Initialize()
    {
        KeyTraceTailwind.Register();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (Lifetime is SingleViewApplicationLifetime singleView)
        {
            singleView.MainView = string.Equals(InitialPage, "tray", StringComparison.OrdinalIgnoreCase)
                ? new TrayPreviewView { Opaque = TrayOpaque }
                : new MainView { InitialPage = InitialPage };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
