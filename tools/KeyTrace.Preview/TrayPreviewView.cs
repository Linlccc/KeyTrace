using System;
using AwAUI.UI;
using KeyTrace.Services;
using KeyTrace.Views;

namespace KeyTrace.Preview;

/// <summary>托盘菜单的无头预览：在模拟桌面壁纸与任务栏上叠放与真实窗口同尺寸的自绘菜单。</summary>
internal sealed class TrayPreviewView : Component
{
    public bool Opaque { get; set; }

    protected override Node Build()
    {
        int margin = Opaque ? 0 : TrayMenuHost.ShadowMargin;
        int windowWidth = TrayMenuView.PanelWidth + margin * 2;
        int windowHeight = TrayMenuView.PanelHeight + margin * 2;

        Div desktop = new()
        {
            Class = "kt-shell",
            Style = "position: relative; width: 100vw; height: 100vh; overflow: hidden; background-image: linear-gradient(135deg, #14113a 0%, #2b1d6e 34%, #5b2bd6 64%, #c2459f 100%);",
        };
        desktop.Children.Add(new Div
        {
            Style = "position: absolute; left: -160px; top: -200px; width: 620px; height: 620px; border-radius: 9999px; background-image: radial-gradient(circle at 50% 50%, rgba(124, 92, 255, 0.50) 0%, rgba(124, 92, 255, 0) 68%);",
        });
        desktop.Children.Add(new Div
        {
            Style = "position: absolute; right: -180px; top: -160px; width: 640px; height: 640px; border-radius: 9999px; background-image: radial-gradient(circle at 50% 50%, rgba(255, 105, 180, 0.42) 0%, rgba(255, 105, 180, 0) 68%);",
        });
        desktop.Children.Add(new Div
        {
            Style = "position: absolute; left: 30%; bottom: -220px; width: 560px; height: 560px; border-radius: 9999px; background-image: radial-gradient(circle at 50% 50%, rgba(56, 189, 248, 0.34) 0%, rgba(56, 189, 248, 0) 68%);",
        });

        // 模拟桌面上的一个窗口轮廓，让弹窗投影有参照
        Div ghost = new()
        {
            Style = "position: absolute; left: 44px; top: 48px; width: 300px; height: 210px; border-radius: 14px; background-color: rgba(255, 255, 255, 0.10); border: 1px solid rgba(255, 255, 255, 0.14);",
        };
        ghost.Children.Add(new Div { Style = "position: absolute; left: 14px; top: 14px; width: 90px; height: 10px; border-radius: 5px; background-color: rgba(255, 255, 255, 0.28);" });
        ghost.Children.Add(new Div { Style = "position: absolute; left: 14px; top: 38px; width: 180px; height: 8px; border-radius: 4px; background-color: rgba(255, 255, 255, 0.16);" });
        ghost.Children.Add(new Div { Style = "position: absolute; left: 14px; top: 56px; width: 140px; height: 8px; border-radius: 4px; background-color: rgba(255, 255, 255, 0.12);" });
        desktop.Children.Add(ghost);

        string popupStyle = Opaque
            ? $"position: absolute; right: 10px; bottom: 56px; width: {windowWidth}px; height: {windowHeight}px; border-radius: 8px; overflow: hidden;"
            : $"position: absolute; right: 10px; bottom: 56px; width: {windowWidth}px; height: {windowHeight}px;";
        Div popup = new() { Style = popupStyle };
        popup.Children.Add(new TrayMenuView { Transparent = !Opaque });
        desktop.Children.Add(popup);

        Div taskbar = new()
        {
            Style = "position: absolute; left: 0; right: 0; bottom: 0; height: 46px; display: flex; align-items: center; justify-content: flex-end; gap: 8px; padding: 0 12px; background-color: rgba(10, 8, 26, 0.82); border-top: 1px solid rgba(255, 255, 255, 0.08);",
        };
        taskbar.Children.Add(new Div { Style = "width: 14px; height: 14px; border-radius: 4px; background-color: rgba(255, 255, 255, 0.25);" });
        taskbar.Children.Add(new Div { Style = "width: 14px; height: 14px; border-radius: 9999px; background-color: rgba(255, 255, 255, 0.25);" });
        taskbar.Children.Add(new Div { Style = "width: 14px; height: 14px; border-radius: 3px; background-color: rgba(255, 255, 255, 0.25);" });
        Div active = new()
        {
            Style = "position: relative; width: 34px; height: 34px; margin-left: 6px; border-radius: 10px; background-image: linear-gradient(135deg, #8b5cf6 0%, #6d3bff 48%, #c04bff 100%); box-shadow: 0 0 0 1px rgba(255, 255, 255, 0.22), 0 6px 14px -6px rgba(119, 71, 255, 0.85);",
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
