using System.Diagnostics;
using System.Reflection;

namespace KeyTrace.Services;

public static class AppConstants
{
    public const string AppName = "KeyTrace";
    public const string AppId = "com.linlccc.keytrace";
    public const string Author = "Linlccc";
    public const string License = "MIT";
    public const string HomepageUrl = "https://github.com/Linlccc/KeyTrace";
    public const string ReleasesUrl = HomepageUrl + "/releases";
    public const string IssuesUrl = HomepageUrl + "/issues";
    public const int SaveIntervalMs = 5000;

    /// <summary>版本号，来自 Directory.Build.props；去掉构建时附加的提交号。</summary>
    public static string Version { get; } = typeof(AppConstants).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";
}

public static class AppPaths
{
    static string? _dataDir;

    public static string DataDir => _dataDir ??= ResolveDataDir();

    public static string LogsDir
    {
        get
        {
            string dir = Path.Combine(DataDir, "logs");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string DatabasePath => Path.Combine(DataDir, "keytrace.db");

    public static string PreferencesPath => Path.Combine(DataDir, "preferences.json");

    static string ResolveDataDir()
    {
        string baseDir;
        if (OperatingSystem.IsWindows())
        {
            baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }
        else if (OperatingSystem.IsMacOS())
        {
            baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support");
        }
        else
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            baseDir = Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } xdg ? xdg : Path.Combine(home, ".local", "share");
        }

        string dir = Path.Combine(baseDir, AppConstants.AppName);
        Directory.CreateDirectory(dir);
        return dir;
    }
}

/// <summary>极简文件日志（按天分文件，写入失败时静默忽略）。</summary>
public static class AppLog
{
    static readonly object Gate = new();
    static string? _file;

    public static void Init()
    {
        lock (Gate)
        {
            try
            {
                DateTime now = DateTime.Now;
                _file = Path.Combine(AppPaths.LogsDir, $"app-{now:yyyyMMdd}.log");
                foreach (string old in Directory.EnumerateFiles(AppPaths.LogsDir, "app-*.log"))
                {
                    try
                    {
                        if (File.GetLastWriteTime(old) < now.AddDays(-7)) File.Delete(old);
                    }
                    catch
                    {
                        // 忽略清理失败
                    }
                }
            }
            catch
            {
                _file = null;
            }
        }
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? exception = null)
        => Write("ERROR", exception is null ? message : $"{message}: {exception}");

    static void Write(string level, string message)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
        Debug.WriteLine(line);
        try
        {
            lock (Gate)
            {
                if (_file is not null) File.AppendAllText(_file, line + Environment.NewLine);
            }
        }
        catch
        {
            // 日志写入失败不影响主流程
        }
    }
}
