using AwAUI;
using AwAUI.Desktop;
using AwAUI.Platform;
using AwAUI.UI;
using KeyTrace.Services;

namespace KeyTrace;

public static class Program
{
    public static int Main(string[] args)
    {
        AppHost.Prepare(args);

        // 平台必须在服务初始化之前创建：托盘图标与全局快捷键依赖平台服务且在窗口创建前就要注册（静默启动不会创建窗口）
        PlatformBackend platform = DesktopPlatform.Create();
        AppHost.AttachPlatform(platform);
        try
        {
            // 命令行 --software / --devtools 由 AwAUI 自行解析
            return AwAppBuilder.Create()
                .UsePlatform(platform)
                .UseAppId(AppConstants.AppId)
                .UseSingleInstance(AppConstants.AppId, _ => AppHost.ShowMainWindow(null))
                .UseShutdownMode(ShutdownMode.OnExplicitShutdown)
                .ConfigureHost((_, ctx) => AppFonts.Register(ctx.TextEngine.Fonts))
#if DEBUG
                .UseDevToolsPanel()
#endif
                .Run<KeyTraceApp>(args);
        }
        finally
        {
            (platform as IDisposable)?.Dispose();
        }
    }
}
