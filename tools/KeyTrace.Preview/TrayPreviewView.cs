using System;
using AwAUI.UI;
using KeyTrace.Views;

namespace KeyTrace.Preview;

/// <summary>托盘菜单的无头预览：在模拟桌面壁纸与任务栏上叠放与真实窗口同尺寸的自绘菜单。</summary>
internal sealed class TrayPreviewView : Component
{
    public bool Opaque { get; set; }

    protected override Node Build()
    {
        int windowWidth = TrayMenuView.PanelWidth;
        int windowHeight = TrayMenuView.PanelHeight;

        Div desktop = new()
        {
            Class = "kt-shell",
            Style = "position: relative; width: 100vw; height: 100vh; overflow: hidden; background-image: linear-gradient(160deg, #23262b 0%, #1b1d21 45%, #141518 100%);",
        };

        // 模拟桌面上的一个窗口轮廓，让弹窗投影有参照
        Div ghost = new()
        {
            Style = "position: absolute; left: 44px; top: 48px; width: 300px; height: 210px; border-radius: 10px; background-color: rgba(255, 255, 255, 0.06); border: 1px solid rgba(255, 255, 255, 0.10);",
        };
        ghost.Children.Add(new Div { Style = "position: absolute; left: 14px; top: 14px; width: 90px; height: 10px; border-radius: 5px; background-color: rgba(255, 255, 255, 0.20);" });
        ghost.Children.Add(new Div { Style = "position: absolute; left: 14px; top: 38px; width: 180px; height: 8px; border-radius: 4px; background-color: rgba(255, 255, 255, 0.12);" });
        ghost.Children.Add(new Div { Style = "position: absolute; left: 14px; top: 56px; width: 140px; height: 8px; border-radius: 4px; background-color: rgba(255, 255, 255, 0.09);" });
        desktop.Children.Add(ghost);

        string popupStyle = Opaque
            ? $"position: absolute; right: 10px; bottom: 56px; width: {windowWidth}px; height: {windowHeight}px; border-radius: 4px; overflow: hidden;"
            : $"position: absolute; right: 10px; bottom: 56px; width: {windowWidth}px; height: {windowHeight}px;";
        Div popup = new() { Style = popupStyle };
        popup.Children.Add(new TrayMenuView { Transparent = !Opaque });
        desktop.Children.Add(popup);

        Div taskbar = new()
        {
            Style = "position: absolute; left: 0; right: 0; bottom: 0; height: 46px; display: flex; align-items: center; justify-content: flex-end; gap: 8px; padding: 0 12px; background-color: rgba(16, 17, 19, 0.92); border-top: 1px solid rgba(255, 255, 255, 0.06);",
        };
        taskbar.Children.Add(new Div { Style = "width: 14px; height: 14px; border-radius: 4px; background-color: rgba(255, 255, 255, 0.18);" });
        taskbar.Children.Add(new Div { Style = "width: 14px; height: 14px; border-radius: 9999px; background-color: rgba(255, 255, 255, 0.18);" });
        taskbar.Children.Add(new Div { Style = "width: 14px; height: 14px; border-radius: 3px; background-color: rgba(255, 255, 255, 0.18);" });
        Div active = new()
        {
            Style = "position: relative; width: 34px; height: 34px; margin-left: 6px; border-radius: 8px; background-image: linear-gradient(135deg, #8b5cf6 0%, #6d3bff 48%, #c04bff 100%); box-shadow: 0 0 0 1px rgba(255, 255, 255, 0.16);",
        };
        Div glyphRowA = new() { Style = "position: absolute; left: 8px; top: 10px; display: flex; gap: 2px;" };
        Div glyphRowB = new() { Style = "position: absolute; left: 8px; top: 16px; display: flex; gap: 2px;" };
        for (int i = 0; i < 4; i++)
        {
            glyphRowA.Children.Add(new Div { Style = "width: 3px; height: 3px; border-radius: 1px; background-color: #ffffff;" });
            glyphRowB.Children.Add(new Div { Style = "width: 3px; height: 3px; border-radius: 1px; background-color: #ffffff;" });
        }
        active.Children.Add(glyphRowA);
        active.Children.Add(glyphRowB);
        active.Children.Add(new Div { Style = "position: absolute; left: 11px; top: 22px; width: 12px; height: 3px; border-radius: 1.5px; background-color: #ffffff;" });
        taskbar.Children.Add(active);
        taskbar.Children.Add(new Text { Style = "margin-left: 8px; font-size: 12px; font-weight: 600; color: rgba(255, 255, 255, 0.86);", Children = { "21:36" } });
        desktop.Children.Add(taskbar);

        return desktop;
    }
}
