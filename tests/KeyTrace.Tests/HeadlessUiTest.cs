using AwAUI;
using AwAUI.Graphics;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.UI;
using KeyTrace.Models;
using KeyTrace.Services;
using KeyTrace.Views;
using SharpHook.Data;
using Xunit;

namespace KeyTrace.Tests;

/// <summary>无头界面测试的公共部分：挂载视图并模拟鼠标与键盘。共用全局服务，因此不并行执行。</summary>
[Collection("ui")]
public abstract class HeadlessUiTest : IDisposable
{
    readonly HeadlessPlatform _platform = new() { DefaultScale = 1 };
    readonly SoftwareRenderBackend _renderer = new();
    readonly ManualUIClock _clock = new();
    readonly List<UIDiagnostic> _errors = [];
    readonly HeadlessWindow _window;
    readonly SingleViewApplicationLifetime _lifetime;
    readonly IDisposable _session;
    TimeSpan _time;

    protected HeadlessUiTest(Component view)
    {
        AppServices.Prefs.Attach(new MemoryPreferencesStore());
        AppServices.Configure(new DemoStatsSource(), null, isDemo: true);
        AppServices.SetPauseHandler(paused => AppServices.Live.SetPaused(paused));
        AppServices.Live.SetStatus(RecordingStatus.Running);
        AppServices.Live.SetPaused(false);
        AppServices.SetHotkeyState(true, true);
        AppServices.Range.Select(RangeKind.Today);
        _window = (HeadlessWindow)_platform.CreateWindow(new WindowOptions { Size = new Size(1280, 3000) });
        FontCollection fonts = new() { SystemFonts = SystemFonts.Default };
        AppFonts.Register(fonts);
        _lifetime = new SingleViewApplicationLifetime(_window, _platform, _renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                host.Root.Clock = _clock;
                host.Root.Diagnostic += d => { if (d.Severity == DiagnosticSeverity.Error) _errors.Add(d); };
            },
        };
        _session = _lifetime.Attach(new TestApplication(view));
        Settle();
    }

    public void Dispose()
    {
        _session.Dispose();
        _renderer.Dispose();
        AppServices.Range.Select(RangeKind.Today);
        Assert.Empty(_errors);
    }

    sealed class TestApplication(Component view) : Application
    {
        public override void Initialize() => KeyTraceTailwind.Register();

        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = view;
            base.OnFrameworkInitializationCompleted();
        }
    }

    protected void Settle()
    {
        for (int i = 0; i < 6; i++)
        {
            _clock.Advance(_platform.FrameInterval);
            _platform.RunFrame();
        }
    }

    /// <summary>等页面入场动画播完，量位置前调用。</summary>
    protected void SettleAnimations()
    {
        for (int i = 0; i < 6; i++) Settle();
    }

    protected List<Element> All(string className, string? text = null)
    {
        List<Element> result = [];
        Visit(_lifetime.Host!.Root.RootElement);
        return result;

        void Visit(Element element)
        {
            if (element.HasClass(className) && (text is null || element.TextContent.Contains(text, StringComparison.Ordinal))) result.Add(element);
            foreach (Element child in element.Children) Visit(child);
        }
    }

    protected Element One(string className, string? text = null) => Assert.Single(All(className, text));

    protected void Click(Element element)
    {
        // 元素坐标是缩放前的逻辑坐标，指针事件用窗口坐标
        Point center = element.GetBoundingClientRect().Center;
        float scale = (float)ContentScale;
        ClickAt(new Point(center.X * scale, center.Y * scale));
    }

    protected void ClickAt(Point point)
    {
        Send(RawPointerEventType.Move, PointerButtons.None, PointerButtons.None);
        Send(RawPointerEventType.Down, PointerButtons.Left, PointerButtons.Left);
        Send(RawPointerEventType.Up, PointerButtons.Left, PointerButtons.None);
        Settle();

        void Send(RawPointerEventType type, PointerButtons changed, PointerButtons pressed)
            => _window.SendPointer(new RawPointerEvent(type, PointerType.Mouse, 1, point, changed, pressed, KeyModifiers.None, _time += TimeSpan.FromMilliseconds(16)));
    }

    protected void Press(PhysicalKey key, KeyModifiers modifiers = KeyModifiers.None)
    {
        _window.SendKey(new RawKeyEvent(RawKeyEventType.Down, key, modifiers, false, 0, _time += TimeSpan.FromMilliseconds(16)));
        _window.SendKey(new RawKeyEvent(RawKeyEventType.Up, key, modifiers, false, 0, _time += TimeSpan.FromMilliseconds(16)));
        Settle();
    }

    protected double ContentScale
    {
        get => _lifetime.Host!.ContentScale;
        set => _lifetime.Host!.ContentScale = value;
    }

    protected void Resize(float width, float height)
    {
        _window.Resize(new Size(width, height), 1);
        Settle();
    }

    protected static Element? TryFind(Element root, string className)
        => root.HasClass(className) ? root : root.Children.Select(child => TryFind(child, className)).FirstOrDefault(match => match is not null);
}
