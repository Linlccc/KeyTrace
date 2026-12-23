using AutoLaunch;

namespace KeyTrace.Services;

/// <summary>开机自启动（基于 AutoLaunch 包：Windows 注册表 Run 项 / macOS LaunchAgent / Linux XDG autostart）。</summary>
public static class AutoStartService
{
    const string LegacyLinuxEntryName = "keytrace.desktop";
    static readonly object s_gate = new();
    static SafeAutoLauncher? s_launcher;

    public static bool IsSupported => AutoLauncher.IsSupported();

    public static bool IsEnabled()
    {
        SafeAutoLauncher? launcher = GetLauncher();
        if (launcher is null) return false;
        try
        {
            (bool success, bool enabled) = launcher.TryGetStatus();
            if (!success) Warn("query", launcher);
            return success && enabled;
        }
        catch (Exception ex)
        {
            AppLog.Warn("Auto-start query failed: " + ex.Message);
            return false;
        }
    }

    public static bool SetEnabled(bool enabled)
    {
        SafeAutoLauncher? launcher = GetLauncher();
        if (launcher is null) return false;
        try
        {
            bool ok = enabled ? launcher.TryEnable() : launcher.TryDisable();
            if (!ok)
            {
                Warn(enabled ? "enable" : "disable", launcher);
                return false;
            }
            if (enabled) DeleteLegacyLinuxEntry();
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Warn("Auto-start update failed: " + ex.Message);
            return false;
        }
    }

    static SafeAutoLauncher? GetLauncher()
    {
        lock (s_gate)
        {
            if (s_launcher is not null) return s_launcher;
            if (!AutoLauncher.IsSupported()) return null;
            try
            {
                s_launcher = new AutoLaunchBuilder()
                    .Automatic()
                    .SetAppName(AppConstants.AppName)
                    .SetWorkScope(WorkScope.CurrentUser)
                    .SetArgs(new[] { "--autostart" })
                    .SetIdentifiers(new[] { AppConstants.AppId })
                    .SetExtraConfigIf(OperatingSystem.IsLinux(), "X-GNOME-Autostart-enabled=true")
                    .BuildSafe();
            }
            catch (Exception ex)
            {
                AppLog.Warn("Auto-start initialization failed: " + ex.Message);
            }
            return s_launcher;
        }
    }

    static void Warn(string action, SafeAutoLauncher launcher)
    {
        Exception? ex = launcher.TakeLastException();
        AppLog.Warn($"Auto-start {action} failed: " + (ex?.Message ?? "unknown error"));
    }

    /// <summary>旧版手写的 Linux 自启动项使用小写文件名，与 AutoLaunch 的命名不一致，启用时顺带清理。</summary>
    static void DeleteLegacyLinuxEntry()
    {
        if (!OperatingSystem.IsLinux()) return;
        try
        {
            string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "autostart", LegacyLinuxEntryName);
            if (File.Exists(legacy)) File.Delete(legacy);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Removing legacy auto-start entry failed: " + ex.Message);
        }
    }
}
