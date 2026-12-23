using AwAUI.UI;
using KeyTrace.Services;

namespace KeyTrace;

public sealed class KeyTraceApp : Application
{
    public override void Initialize()
    {
        KeyTraceTailwind.Register();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (Lifetime is not DesktopApplicationLifetime desktop) return;
        AppHost.InitializeServices(desktop);
        if (!AppHost.IsSilentStart) AppHost.ShowMainWindow(null);
    }

    public override void OnExit(int exitCode)
    {
        AppHost.Shutdown();
        base.OnExit(exitCode);
    }
}
