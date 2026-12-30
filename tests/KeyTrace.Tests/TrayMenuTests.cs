using AwAUI.Platform;
using KeyTrace.Services;
using KeyTrace.Views;
using Xunit;

namespace KeyTrace.Tests;

public sealed class TrayMenuTests : HeadlessUiTest
{
    static readonly List<string> s_actions = [];

    public TrayMenuTests() : base(new TrayMenuView
    {
        OpenRequested = page => s_actions.Add("open:" + page),
        TogglePauseRequested = AppServices.TogglePause,
        DataDirRequested = () => s_actions.Add("data"),
        ExitRequested = () => s_actions.Add("exit"),
        DismissRequested = () => s_actions.Add("dismiss"),
    })
    {
        s_actions.Clear();
        Resize(TrayMenuView.PanelWidth, TrayMenuView.PanelHeight);
    }

    [Fact]
    public void Buttons_OpenPagesAndRunActions()
    {
        Click(One("kt-tray-open"));
        Click(One("kt-tray-player"));
        Click(One("kt-tray-stat", "今日点击"));
        Click(One("kt-tray-slot", "日志"));
        Click(One("kt-tray-slot", "设置"));
        Click(One("kt-tray-link", "数据目录"));
        Click(One("kt-tray-exit"));
        Assert.Equal(["open:", "open:hero", "open:mouse", "open:history", "open:settings", "data", "exit"], s_actions);
    }

    [Fact]
    public void Pause_TogglesInPlace()
    {
        Click(One("kt-tray-pause", "暂停记录"));
        Assert.True(AppServices.Live.IsPaused);
        Click(One("kt-tray-pause", "继续记录"));
        Assert.False(AppServices.Live.IsPaused);
    }

    [Fact]
    public void Escape_Dismisses()
    {
        Press(PhysicalKey.Escape);
        Assert.Equal(["dismiss"], s_actions);
    }

    [Fact]
    public void Content_FitsThePanel()
    {
        float bottom = One("kt-tray-actions").GetBoundingClientRect().Bottom;
        Assert.True(bottom + 4 <= One("kt-tray-dock").GetBoundingClientRect().Top);
        Assert.True(One("kt-tray-exit").GetBoundingClientRect().Bottom <= TrayMenuView.PanelHeight);
    }
}
