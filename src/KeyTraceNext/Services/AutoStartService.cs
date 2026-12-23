using Microsoft.Win32;

namespace KeyTraceNext.Services;

/// <summary>开机自启动（Windows 注册表 Run 项 / macOS LaunchAgent / Linux XDG autostart）。</summary>
public static class AutoStartService
{
    const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunValueName = "KeyTraceNext";

    static string MacPlistPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents", AppConstants.AppId + ".plist");

    static string LinuxDesktopPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "autostart", "keytracenext.desktop");

    static string? LaunchCommand
    {
        get
        {
            string? exe = Environment.ProcessPath;
            return string.IsNullOrEmpty(exe) ? null : $"\"{exe}\" --autostart";
        }
    }

    public static bool IsSupported => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux();

    public static bool IsEnabled()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
                return key?.GetValue(RunValueName) is string value && value.Length > 0;
            }

            if (OperatingSystem.IsMacOS()) return File.Exists(MacPlistPath);
            if (OperatingSystem.IsLinux()) return File.Exists(LinuxDesktopPath);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Auto-start query failed: " + ex.Message);
        }
        return false;
    }

    public static bool SetEnabled(bool enabled)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
                if (key is null) return false;
                if (enabled)
                {
                    string? command = LaunchCommand;
                    if (command is null) return false;
                    key.SetValue(RunValueName, command, RegistryValueKind.String);
                }
                else
                {
                    key.DeleteValue(RunValueName, throwOnMissingValue: false);
                }
                return true;
            }

            if (OperatingSystem.IsMacOS())
            {
                if (!enabled)
                {
                    if (File.Exists(MacPlistPath)) File.Delete(MacPlistPath);
                    return true;
                }
                string? exe = Environment.ProcessPath;
                if (exe is null) return false;
                Directory.CreateDirectory(Path.GetDirectoryName(MacPlistPath)!);
                string plist = $"""
                    <?xml version="1.0" encoding="UTF-8"?>
                    <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
                    <plist version="1.0">
                    <dict>
                        <key>Label</key>
                        <string>{AppConstants.AppId}</string>
                        <key>ProgramArguments</key>
                        <array>
                            <string>{System.Security.SecurityElement.Escape(exe)}</string>
                            <string>--autostart</string>
                        </array>
                        <key>RunAtLoad</key>
                        <true/>
                    </dict>
                    </plist>
                    """;
                File.WriteAllText(MacPlistPath, plist);
                return true;
            }

            if (OperatingSystem.IsLinux())
            {
                if (!enabled)
                {
                    if (File.Exists(LinuxDesktopPath)) File.Delete(LinuxDesktopPath);
                    return true;
                }
                string? command = LaunchCommand;
                if (command is null) return false;
                Directory.CreateDirectory(Path.GetDirectoryName(LinuxDesktopPath)!);
                string entry = $"""
                    [Desktop Entry]
                    Type=Application
                    Name=KeyTraceNext
                    Comment=Keyboard & mouse usage statistics
                    Exec={command}
                    Terminal=false
                    X-GNOME-Autostart-enabled=true
                    """;
                File.WriteAllText(LinuxDesktopPath, entry);
                return true;
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("Auto-start update failed: " + ex.Message);
        }
        return false;
    }
}
