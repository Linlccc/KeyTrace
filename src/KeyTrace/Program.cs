using AwA.Arc.Fonts;
using AwAUI;
using AwAUI.Desktop;
#if DEBUG
using AwAUI.DevTools;
#endif
using AwAUI.Platform;
using AwAUI.UI;
using KeyTrace.Services;

namespace KeyTrace;

public static class Program
{
    public static int Main(string[] args)
    {
        bool preferGpu = !Array.Exists(args, a => a.Equals("--software", StringComparison.OrdinalIgnoreCase));
#if DEBUG
        bool openDevTools = Array.Exists(args, a => a.Equals("--devtools", StringComparison.OrdinalIgnoreCase));
#endif

        AppHost.Prepare(args);

        // 平台必须在服务初始化之前创建：托盘图标与全局快捷键依赖平台服务且在窗口创建前就要注册（静默启动不会创建窗口）
        PlatformBackend platform = DesktopPlatform.Create();
        AppHost.AttachPlatform(platform);
        try
        {
            return AwAppBuilder.Create()
                .UsePlatform(platform)
                .UseGpuRenderer(preferGpu)
                .UseAppId(AppConstants.AppId)
                .UseSingleInstance(AppConstants.AppId, _ => AppHost.ShowMainWindow(null))
                .UseShutdownMode(ShutdownMode.OnExplicitShutdown)
                .ConfigureHost((host, ctx) =>
                {
                    ctx.TextEngine.UseArcFonts();
#if DEBUG
                    DevToolsPanel panel = DevToolsPanel.Attach(host, ctx.Platform, ctx.Renderer, ctx.TextEngine);
                    if (openDevTools) panel.Open();
#endif
                })
                .Run<KeyTraceApp>(args);
        }
        finally
        {
            (platform as IDisposable)?.Dispose();
        }
    }
}
