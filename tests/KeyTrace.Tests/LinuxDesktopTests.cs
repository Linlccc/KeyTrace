using AwAUI;
using KeyTrace.Native;
using KeyTrace.Services;
using Xunit;

namespace KeyTrace.Tests;

/// <summary>Linux 桌面相关的纯逻辑：输入设备权限判断与托盘菜单位置。</summary>
public sealed class LinuxDesktopTests
{
    const string Devices = """
        I: Bus=0019 Vendor=0000 Product=0001 Version=0000
        N: Name="Power Button"
        H: Handlers=kbd event0 

        N: Name="AT Translated Set 2 keyboard"
        H: Handlers=sysrq kbd event1 leds 

        N: Name="USB Receiver"
        H: Handlers=sysrq kbd mouse0 event2 leds 

        N: Name="Gamepad"
        H: Handlers=kbd event3 js0 

        N: Name="HDA Intel PCH Headphone"
        H: Handlers=event4 
        """;

    [Fact]
    public void ParseDevices_KeepsKeyboardsAndMiceOnly()
    {
        Assert.Equal(
        [
            new("/dev/input/event0", true, false),
            new("/dev/input/event1", true, false),
            new("/dev/input/event2", true, true),
        ], LinuxInputAccess.ParseDevices(Devices));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("event3", false)] // 手柄默认可读，不代表已授权
    [InlineData("event1", false)] // 只有键盘可读
    [InlineData("event1 event2", true)]
    public void CanRead_NeedsKeyboardAndMouse(string readable, bool expected)
    {
        string[] nodes = readable.Split(' ');
        Assert.Equal(expected, LinuxInputAccess.CanRead(LinuxInputAccess.ParseDevices(Devices), path => nodes.Contains(Path.GetFileName(path))));
    }

    [Fact]
    public void CanRead_IgnoresMissingDeviceKinds()
    {
        Assert.True(LinuxInputAccess.CanRead([], _ => false));
        Assert.True(LinuxInputAccess.CanRead([new("/dev/input/event1", true, false)], _ => true));
    }

    [Theory]
    [InlineData("wayland", null, true)]
    [InlineData("Wayland", null, true)]
    [InlineData("tty", "wayland-0", true)]
    [InlineData("x11", null, false)]
    [InlineData(null, "", false)]
    public void WaylandSession_MatchesHookBackend(string? type, string? display, bool expected)
        => Assert.Equal(expected, LinuxInputAccess.IsWaylandSession(type, display));

    [Theory]
    [InlineData("ubuntu:GNOME", 0, 0, true)]
    [InlineData("ubuntu:GNOME", 32, 0, true)]
    [InlineData("XFCE", 28, 0, true)]
    [InlineData("MATE", 28, 28, true)]
    [InlineData("KDE", 0, 44, false)]
    [InlineData("X-Cinnamon", 0, 40, false)]
    [InlineData(null, 0, 0, false)]
    public void Tray_IsFoundFromDesktopAndPanels(string? desktop, int topPanel, int bottomPanel, bool expected)
    {
        Rect bounds = new(0, 0, 1920, 1080);
        Rect work = new(0, topPanel, 1920, 1080 - topPanel - bottomPanel);
        Assert.Equal(expected, TrayMenuHost.IsLinuxTrayOnTop(bounds, work, desktop));
    }

    [Fact]
    public void Menu_StaysInTheTrayCorner()
    {
        Rect work = new(66, 32, 1854, 1048);
        Size size = new(300, 400);
        Assert.Equal(new Point(1610, 42), TrayMenuHost.Place(work, size, top: true));
        Assert.Equal(new Point(1610, 670), TrayMenuHost.Place(work, size, top: false));
        // 放不下时不越过左上角
        Assert.Equal(new Point(76, 42), TrayMenuHost.Place(work, new Size(3000, 3000), top: false));
    }
}
