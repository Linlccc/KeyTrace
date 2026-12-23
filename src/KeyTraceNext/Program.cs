using AwA.Arc.Fonts;
using AwAUI;
using AwAUI.Desktop;
using AwAUI.DevTools;
using AwAUI.Platform;
using AwAUI.UI;
using KeyTraceNext.Services;

namespace KeyTraceNext;

public static class Program
{
    public static int Main(string[] args)
    {
        bool preferGpu = !Array.Exists(args, a => a.Equals("--software", StringComparison.OrdinalIgnoreCase));
        bool openDevTools = Array.Exists(args, a => a.Equals("--devtools", StringComparison.OrdinalIgnoreCase));

        AppHost.Prepare(args);

        // 平台必须在服务初始化之前创建：托盘图标与全局快捷键依赖平台服务且在窗口创建前就要注册（静默启动不会创建窗口）
        PlatformBackend platform = DesktopPlatform.Create();
        AppHost.AttachPlatform(platform);
        try
        {
            return AwAppBuilder.Create()
                .UsePlatform(platform)
                .UseGpuRenderer(preferGpu)
                .UseDefaultTextEngine()
                .UseAppId(AppConstants.AppId)
                .UseSingleInstance(AppConstants.AppId, _ => AppHost.ShowMainWindow(null))
                .UseShutdownMode(ShutdownMode.OnExplicitShutdown)
                .ConfigureHost((host, ctx) =>
                {
                    ctx.TextEngine.UseArcFonts();
                    DevToolsPanel panel = DevToolsPanel.Attach(host, ctx.Platform, ctx.Renderer, ctx.TextEngine);
                    if (openDevTools) panel.Open();
                })
                .Run<KeyTraceApp>(args);
        }
        finally
        {
            (platform as IDisposable)?.Dispose();
        }
    }
}
