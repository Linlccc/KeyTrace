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

/// <summary>用无头窗口驱动主界面，验证鼠标与键盘都能操作各控件。</summary>
public sealed class UiInteractionTests() : HeadlessUiTest(new MainView())
{
    void Open(string label) => Click(One("kt-hotbar-slot", label));

    [Fact]
    public void Navigation_WorksWithMouseAndKeyboard()
    {
        foreach (string label in (string[])["角色", "战报", "键盘", "鼠标", "日志", "设置", "战斗"])
        {
            Open(label);
            Assert.True(One("kt-hotbar-slot", label).HasClass("is-active"));
        }
        One("kt-hotbar-slot", "键盘").Focus();
        Press(PhysicalKey.Enter);
        Assert.NotEmpty(All("kt-stage-title", "键盘热力图"));
        One("kt-hotbar-slot", "鼠标").Focus();
        Press(PhysicalKey.Space);
        Assert.NotEmpty(All("kt-stage-title", "鼠标分析"));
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
        Open("战报");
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
        Click(One("kt-option", "记录"));
        Click(One("kt-chip", "15 分钟"));
        Assert.Equal(15, AppServices.Prefs.IdleGapMinutes);

        bool before = AppServices.Prefs.RecordKeyboard;
        Element toggle = TryFind(One("kt-setting-title", "记录键盘事件").Parent!.Parent!, "kt-switch")!;
        Click(toggle);
        Assert.Equal(!before, AppServices.Prefs.RecordKeyboard);

        Click(One("kt-option", "外观"));
        Click(One("kt-theme-card", "深色"));
        Assert.Equal(ThemeMode.Dark, AppServices.Prefs.Theme);

        Assert.False(One("kt-shell").HasClass("no-motion"));
        Click(TryFind(One("kt-setting-title", "界面动效").Parent!.Parent!, "kt-switch")!);
        Assert.False(AppServices.Prefs.Animations);
        Assert.True(One("kt-shell").HasClass("no-motion"));
    }

    [Fact]
    public void Settings_HotkeyCanBeRecordedAndCancelled()
    {
        Open("设置");
        Click(One("kt-option", "记录"));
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

        Open("日志");
        int all = All("kt-event-row").Count;
        Assert.True(all > 0);
        Click(One("kt-chip", "滚轮"));
        Assert.All(All("kt-event-row"), row => Assert.Contains("滚轮", row.TextContent));
        Click(All("kt-event-row")[1]);
        Assert.NotEmpty(All("kt-event-row"));
    }

    [Fact]
    public void Shortcuts_NavigateChangeRangePauseAndHelp()
    {
        Press(PhysicalKey.Digit4);
        Assert.NotEmpty(All("kt-stage-title", "键盘热力图"));
        Press(PhysicalKey.KeyE);
        Assert.NotEmpty(All("kt-stage-title", "鼠标分析"));
        Press(PhysicalKey.KeyQ);
        Press(PhysicalKey.KeyQ);
        Assert.NotEmpty(All("kt-stage-title", "战报"));

        Press(PhysicalKey.BracketRight);
        Assert.Equal(RangeKind.Yesterday, AppServices.Range.SelectedKind);
        Press(PhysicalKey.BracketLeft);
        Assert.Equal(RangeKind.Today, AppServices.Range.SelectedKind);

        Press(PhysicalKey.KeyP);
        Assert.True(AppServices.Live.IsPaused);
        Press(PhysicalKey.KeyP);
        Assert.False(AppServices.Live.IsPaused);

        Press(PhysicalKey.KeyH);
        One("kt-modal");
        Press(PhysicalKey.Escape);
        Assert.Empty(All("kt-modal"));
    }

    [Fact]
    public void Shortcuts_IgnoredWhileTypingOrWithModifiers()
    {
        Press(PhysicalKey.Digit3, KeyModifiers.Control);
        Assert.NotEmpty(All("kt-stage-title", "今日战斗"));

        Open("日志");
        Click(One("kt-input"));
        Press(PhysicalKey.Digit1);
        Press(PhysicalKey.KeyP);
        Assert.NotEmpty(All("kt-stage-title", "冒险日志"));
        Assert.False(AppServices.Live.IsPaused);
    }

    [Fact]
    public void Battle_InputDealsDamageAndBuildsCombo()
    {
        for (int i = 0; i < 3; i++)
        {
            AppServices.Live.NotifyKeyState(KeyCode.VcA, true);
            AppServices.Live.NotifyKeyState(KeyCode.VcA, false);
        }
        Settle();
        Assert.StartsWith("3 连击", One("kt-combo-value").TextContent);
        Assert.Equal(3, All("kt-hit").Count);
    }

    [Fact]
    public void HeroPage_FiltersAndSelectsAchievements()
    {
        Open("角色");
        Assert.Equal(GameRules.Achievements.Count, All("kt-badge").Count);
        Click(One("kt-chip", "未解锁"));
        Assert.InRange(All("kt-badge").Count, 1, GameRules.Achievements.Count - 1);
        Assert.DoesNotContain(All("kt-badge"), badge => badge.HasClass("is-done"));
        Click(One("kt-badge", "全键制霸"));
        Assert.Contains("用过 90 个不同按键", One("kt-badge-detail").TextContent);
    }

    [Fact]
    public void Dashboard_LinksToDetailPages()
    {
        Open("战报");
        Click(All("kt-rank-row")[1]);
        Assert.NotEmpty(All("kt-stage-title", "键盘热力图"));
        Element selected = Assert.Single(All("kt-rank-row"), row => row.HasClass("is-selected"));
        Assert.StartsWith("2", selected.TextContent.TrimStart());

        Open("战报");
        Click(One("kt-stat", "鼠标点击"));
        Assert.NotEmpty(All("kt-stage-title", "鼠标分析"));

        Open("战报");
        AppServices.Range.Select(RangeKind.Last7Days);
        Settle();
        Click(All("kt-col").First(col => col.HasClass("is-link")));
        Assert.Equal(RangeKind.Custom, AppServices.Range.SelectedKind);
        Assert.Equal(DateTime.Today.AddDays(-6), AppServices.Range.CustomStart.Date);
        Assert.Equal(AppServices.Range.CustomStart.Date, AppServices.Range.CustomEnd.Date);
    }

    [Fact]
    public void Settings_MenuStaysInPlaceWhileContentScrolls()
    {
        Resize(1280, 720);
        Open("设置");
        Click(One("kt-option", "记录"));
        SettleAnimations();
        Element menu = One("kt-options-menu");
        ScrollController scroll = menu.GetScrollContainer()!;
        float top = menu.GetBoundingClientRect().Top;
        Assert.True(scroll.MaxOffset.Y > 40);
        scroll.JumpTo(new Point(0, scroll.MaxOffset.Y));
        Settle();
        Assert.Equal(top, One("kt-options-menu").GetBoundingClientRect().Top, 1f);

        // 目录仍可点击，换栏目后从头显示
        Click(One("kt-option", "数据"));
        Assert.True(One("kt-option", "数据").HasClass("is-active"));
        Assert.Equal(0, scroll.OffsetY);
    }

    [Fact]
    public void History_FiltersAndPagerStayInPlaceWhileRowsScroll()
    {
        Resize(1280, 830);
        Open("日志");
        SettleAnimations();
        ScrollController scroll = One("kt-event-top").GetScrollContainer()!;
        float bottom = One("kt-event-pager").GetBoundingClientRect().Bottom;
        scroll.JumpTo(new Point(0, 400));
        Settle();
        float top = One("kt-event-top").GetBoundingClientRect().Top;
        scroll.JumpTo(new Point(0, 700));
        Settle();
        Assert.Equal(top, One("kt-event-top").GetBoundingClientRect().Top, 1f);
        Assert.Equal(bottom, One("kt-event-pager").GetBoundingClientRect().Bottom, 1f);

        Click(One("kt-btn", "下一页"));
        Assert.Contains("第 2 /", One("kt-event-pager").TextContent);
        Assert.Equal(0, scroll.OffsetY);
    }

    [Fact]
    public void Scale_ChangesFromSettingsAndShortcuts()
    {
        Open("设置");
        Click(One("kt-option", "外观"));
        Click(One("kt-chip", "90%"));
        Assert.Equal(90, AppServices.Prefs.UiScale);

        KeyModifiers primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        Press(PhysicalKey.Minus, primary);
        Assert.Equal(75, AppServices.Prefs.UiScale);
        Press(PhysicalKey.Equal, primary | KeyModifiers.Shift);
        Assert.Equal(90, AppServices.Prefs.UiScale);
        Press(PhysicalKey.Digit0, primary);
        Assert.Equal(100, AppServices.Prefs.UiScale);
        Assert.True(One("kt-chip", "100%").HasClass("is-active"));
    }

    [Fact]
    public void Scale_KeepsClicksAligned()
    {
        ContentScale = 1.25;
        Settle();
        Open("键盘");
        Assert.NotEmpty(All("kt-stage-title", "键盘热力图"));
    }

    [Fact]
    public void About_ShowsProgramInformation()
    {
        Open("设置");
        Click(One("kt-option", "关于"));
        string text = One("kt-options-body").TextContent;
        Assert.Contains(AppConstants.Version, text);
        Assert.Contains(AppConstants.HomepageUrl, text);
        Assert.Contains(AppConstants.License, text);
        Assert.DoesNotContain("AwAUI", text);
    }
}
