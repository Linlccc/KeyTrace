using System;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Views;

namespace KeyTrace.Preview;

/// <summary>托盘菜单的无头预览：在像素风桌面与任务栏上叠放与真实窗口同尺寸的自绘菜单。</summary>
internal sealed partial class TrayPreviewView : Component
{
    public bool Opaque { get; set; }

    protected override Node Build()
    {
        int windowWidth = TrayMenuView.PanelWidth;
        int windowHeight = TrayMenuView.PanelHeight;

        Div desktop = new()
        {
            Class = "kt-shell",
            Style = "position: relative; width: 100vw; height: 100vh; overflow: hidden; background-color: #245055; background-image: none;",
        };

        desktop.Children.Add(Band(0, 160, "#1a1a2e"));
        desktop.Children.Add(Band(400, 56, "#3d8078"));
        desktop.Children.Add(Band(456, 9999, "#3a3a55"));

        desktop.Children.Add(Block(64, 40, 96, 16, "#3a3a55"));
        desktop.Children.Add(Block(84, 24, 56, 16, "#3a3a55"));
        desktop.Children.Add(Block(372, 72, 120, 16, "#3a3a55"));
        desktop.Children.Add(Block(396, 56, 72, 16, "#3a3a55"));

        // 模拟桌面上的一个像素风窗口，让弹窗硬投影有参照
        Div ghost = new()
        {
            Style = "position: absolute; left: 48px; top: 48px; width: 304px; height: 216px; background-color: #1a1a2e; border: 2px solid #3a3a55; box-shadow: 4px 4px 0 0 #0a0a16;",
        };
        Div ghostBar = new()
        {
            Style = "height: 24px; display: flex; align-items: center; gap: 4px; padding: 0 8px; background-color: #101020; border-bottom: 2px solid #3a3a55;",
        };
        ghostBar.Children.Add(new Div { Style = "width: 8px; height: 8px; background-color: #e86a5a;" });
        ghostBar.Children.Add(new Div { Style = "width: 8px; height: 8px; background-color: #f2c14e;" });
        ghostBar.Children.Add(new Div { Style = "width: 8px; height: 8px; background-color: #6fb7a5;" });
        ghostBar.Children.Add(new Div { Style = "margin-left: 8px; width: 80px; height: 8px; background-color: #3a3a55;" });
        ghost.Children.Add(ghostBar);
        ghost.Children.Add(Block(16, 44, 116, 12, "#3a3a55"));
        ghost.Children.Add(Block(16, 68, 200, 8, "#24243d"));
        ghost.Children.Add(Block(16, 84, 160, 8, "#24243d"));
        ghost.Children.Add(Block(16, 112, 88, 56, "#24243d"));
        ghost.Children.Add(Block(112, 112, 88, 56, "#24243d"));
        ghost.Children.Add(Block(208, 112, 80, 56, "#24243d"));
        desktop.Children.Add(ghost);

        string popupStyle = Opaque
            ? $"position: absolute; right: 16px; bottom: 64px; width: {windowWidth}px; height: {windowHeight}px; overflow: hidden;"
            : $"position: absolute; right: 16px; bottom: 64px; width: {windowWidth}px; height: {windowHeight}px;";
        Div popup = new() { Style = popupStyle };
        popup.Children.Add(new TrayMenuView { Transparent = !Opaque });
        desktop.Children.Add(popup);

        Div taskbar = new()
        {
            Style = "position: absolute; left: 0; right: 0; bottom: 0; height: 48px; display: flex; align-items: center; justify-content: flex-end; gap: 8px; padding: 0 12px; background-color: #101020; border-top: 2px solid #3a3a55;",
        };
        Div traySlot = new()
        {
            Style = "width: 24px; height: 24px; display: flex; align-items: center; justify-content: center; color: #e8e2d0;",
            Children = { new Icon(AppIcons.LogoMark) { Size = "16px" } },
        };
        taskbar.Children.Add(traySlot);
        taskbar.Children.Add(Block(0, 0, 8, 8, "#6fb7a5"));
        taskbar.Children.Add(Block(0, 0, 8, 8, "#f2c14e"));
        taskbar.Children.Add(Block(0, 0, 8, 8, "#e86a5a"));
        taskbar.Children.Add(new Text { Style = "margin-left: 8px; font-size: 12px; color: #f4f1e8;", Children = { "21:36" } });
        Div active = new()
        {
            Style = "width: 32px; height: 32px; display: flex; align-items: center; justify-content: center; background-color: #f4f1e8; border: 2px solid #0a0a16; box-shadow: inset 0 0 0 2px #e86a5a; color: #1a1a2e;",
            Children = { new Icon(AppIcons.LogoMark) { Size = "16px" } },
        };
        taskbar.Children.Add(active);
        desktop.Children.Add(taskbar);

        return desktop;
    }

    static Div Band(int top, int height, string color) => new()
    {
        Style = $"position: absolute; left: 0; right: 0; top: {top}px; height: {height}px; background-color: {color};",
    };

    static Div Block(int left, int top, int width, int height, string color) => new()
    {
        Style = $"position: absolute; left: {left}px; top: {top}px; width: {width}px; height: {height}px; background-color: {color};",
    };
}
