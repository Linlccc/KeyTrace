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
using Xunit;

namespace KeyTrace.Tests;

/// <summary>用无头窗口驱动真实界面，验证鼠标与键盘都能操作各控件。</summary>
public sealed class UiInteractionTests : IDisposable
{
    readonly HeadlessPlatform _platform = new() { DefaultScale = 1 };
    readonly SoftwareRenderBackend _renderer = new();
    readonly ManualUIClock _clock = new();
    readonly List<UIDiagnostic> _errors = [];
    readonly HeadlessWindow _window;
    readonly SingleViewApplicationLifetime _lifetime;
    readonly IDisposable _session;
    TimeSpan _time;

    public UiInteractionTests()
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
        _session = _lifetime.Attach(new TestApplication());
        Settle();
    }

    public void Dispose()
    {
        _session.Dispose();
        _renderer.Dispose();
        AppServices.Range.Select(RangeKind.Today);
        Assert.Empty(_errors);
    }

    sealed class TestApplication : Application
    {
        public override void Initialize() => KeyTraceTailwind.Register();

        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new MainView();
            base.OnFrameworkInitializationCompleted();
        }
    }

    void Settle()
    {
        for (int i = 0; i < 6; i++)
        {
            _clock.Advance(_platform.FrameInterval);
            _platform.RunFrame();
        }
    }

    List<Element> All(string className, string? text = null)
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

    Element One(string className, string? text = null) => Assert.Single(All(className, text));

    void Click(Element element) => ClickAt(element.GetBoundingClientRect().Center);

    void ClickAt(Point point)
    {
        Send(RawPointerEventType.Move, PointerButtons.None, PointerButtons.None);
        Send(RawPointerEventType.Down, PointerButtons.Left, PointerButtons.Left);
        Send(RawPointerEventType.Up, PointerButtons.Left, PointerButtons.None);
        Settle();

        void Send(RawPointerEventType type, PointerButtons changed, PointerButtons pressed)
            => _window.SendPointer(new RawPointerEvent(type, PointerType.Mouse, 1, point, changed, pressed, KeyModifiers.None, _time += TimeSpan.FromMilliseconds(16)));
    }

    void Press(PhysicalKey key, KeyModifiers modifiers = KeyModifiers.None)
    {
        _window.SendKey(new RawKeyEvent(RawKeyEventType.Down, key, modifiers, false, 0, _time += TimeSpan.FromMilliseconds(16)));
        _window.SendKey(new RawKeyEvent(RawKeyEventType.Up, key, modifiers, false, 0, _time += TimeSpan.FromMilliseconds(16)));
        Settle();
    }

    void Open(string label) => Click(One("kt-hotbar-slot", label));

    [Fact]
    public void Navigation_WorksWithMouseAndKeyboard()
    {
        foreach (string label in (string[])["总览", "键盘", "鼠标", "记录", "设置", "实时"])
        {
            Open(label);
            Assert.Contains(label, One("is-active", label).TextContent);
        }
        One("kt-hotbar-slot", "键盘").Focus();
        Press(PhysicalKey.Enter);
        Assert.NotEmpty(All("kt-hud-title", "键盘热力图"));
        One("kt-hotbar-slot", "鼠标").Focus();
        Press(PhysicalKey.Space);
        Assert.NotEmpty(All("kt-hud-title", "鼠标分析"));
    }

    [Fact]
    public void LiveFeed_MergesContinuousScrolling()
    {
        for (int i = 0; i < 20; i++) AppServices.Live.NotifyWheel(1);
        AppServices.Live.NotifyWheel(-1);
        AppServices.Live.NotifyWheel(-2);
        Settle();
        Assert.Equal(["滚轮向下 3 格", "滚轮向上 20 格"], All("kt-live-log-text").Select(row => row.TextContent));
    }

    [Fact]
    public void PauseButton_TogglesRecording()
    {
        Click(One("kt-hotbar-toggle"));
        Assert.True(AppServices.Live.IsPaused);
        Click(One("kt-hotbar-toggle"));
        Assert.False(AppServices.Live.IsPaused);
    }

    [Fact]
    public void DatePicker_SelectsAndClosesOnEscapeOrOutsideClick()
    {
        Open("总览");
        AppServices.Range.Select(RangeKind.Custom);
        Settle();
        Element trigger = All("kt-date-trigger")[0];

        Click(trigger);
        One("kt-date-pop");
        Press(PhysicalKey.Escape);
        Assert.Empty(All("kt-date-pop"));

        Click(All("kt-date-trigger")[0]);
        ClickAt(new Point(700, 700));
        Assert.Empty(All("kt-date-pop"));

        Click(All("kt-date-trigger")[0]);
        Click(All("kt-cal-nav")[0]);
        Click(All("kt-cal-cell").First(cell => cell.TextContent == "5"));
        Assert.Empty(All("kt-date-pop"));
        Assert.Contains("-05", All("kt-date-trigger")[0].TextContent);
    }

    [Fact]
    public void Settings_ChangePreferences()
    {
        Open("设置");
        Click(One("kt-chip", "15 分钟"));
        Assert.Equal(15, AppServices.Prefs.IdleGapMinutes);

        bool before = AppServices.Prefs.RecordKeyboard;
        Element toggle = TryFind(One("kt-setting-title", "记录键盘事件").Parent!.Parent!, "kt-switch")!;
        Click(toggle);
        Assert.Equal(!before, AppServices.Prefs.RecordKeyboard);

        Click(One("kt-theme-card", "深色"));
        Assert.Equal(ThemeMode.Dark, AppServices.Prefs.Theme);
    }

    [Fact]
    public void Settings_HotkeyCanBeRecordedAndCancelled()
    {
        Open("设置");
        string original = AppServices.Prefs.Hotkey;
        Click(One("kt-hotkey-box"));
        One("is-capturing");
        Press(PhysicalKey.Escape);
        Assert.Empty(All("is-capturing"));
        Assert.Equal(original, AppServices.Prefs.Hotkey);

        Click(One("kt-hotkey-box"));
        Press(PhysicalKey.KeyK, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Empty(All("is-capturing"));
        Assert.True(Hotkeys.TryParse(AppServices.Prefs.Hotkey, out GlobalHotKeyGesture gesture));
        Assert.Equal(PhysicalKey.KeyK, gesture.Key);
    }

    [Fact]
    public void KeyboardAndHistory_RespondToClicks()
    {
        Open("键盘");
        Click(All("keycap").First(cap => cap.TextContent.StartsWith("Tab", StringComparison.Ordinal)));
        Assert.Contains("Tab", Assert.Single(All("is-selected")).TextContent);

        Open("记录");
        int all = All("kt-event-row").Count;
        Assert.True(all > 0);
        Click(One("kt-chip", "滚轮"));
        Assert.All(All("kt-event-row"), row => Assert.Contains("滚轮", row.TextContent));
        Click(All("kt-event-row")[1]);
        Assert.NotEmpty(All("kt-event-row"));
    }

    static Element? TryFind(Element root, string className)
        => root.HasClass(className) ? root : root.Children.Select(child => TryFind(child, className)).FirstOrDefault(match => match is not null);
}
