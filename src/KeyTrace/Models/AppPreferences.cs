using AwAUI.Platform;

namespace KeyTrace.Models;

public enum ThemeMode
{
    System = 0,
    Light = 1,
    Dark = 2,
}

public enum RetentionOption
{
    Days30 = 30,
    Days90 = 90,
    Days180 = 180,
    Days365 = 365,
    Forever = 0,
}

/// <summary>应用偏好设置（持久化到 preferences.json）。</summary>
public sealed class AppPreferences
{
    PreferencesStore? _store;
    readonly List<string> _excludedApps = [];

    public ThemeMode Theme { get; private set; } = ThemeMode.System;

    public bool CloseToTray { get; private set; } = true;

    public bool SilentStart { get; private set; }

    /// <summary>macOS 菜单栏图标使用单色的系统风格，否则使用彩色像素图标。</summary>
    public bool SystemTrayIcon { get; private set; }

    public RetentionOption Retention { get; private set; } = RetentionOption.Days180;

    /// <summary>全局快捷键（GlobalHotKeyGesture 格式，例如 Control+Alt+KeyP）；空字符串表示已禁用。</summary>
    public string Hotkey { get; private set; } = Services.Hotkeys.DefaultGestureText;

    public bool RecordKeyboard { get; private set; } = true;

    public bool RecordMouse { get; private set; } = true;

    /// <summary>连续多少分钟无操作视为空闲（用于活跃时长统计）。</summary>
    public int IdleGapMinutes { get; private set; } = 5;

    /// <summary>是否播放界面动效（战斗、弹跳、场景移动等）。</summary>
    public bool Animations { get; private set; } = true;

    /// <summary>界面缩放百分比（见 <see cref="Services.UiScale.Steps"/>）。</summary>
    public int UiScale { get; private set; } = Services.UiScale.Default;

    /// <summary>处于前台时不记录键鼠事件的进程名（不区分大小写）。</summary>
    public IReadOnlyList<string> ExcludedApps => _excludedApps;

    /// <summary>偏好项发生变化（在调用 <see cref="Update"/> 的线程上触发）。</summary>
    public event Action? Changed;

    public void Attach(PreferencesStore store)
    {
        _store = store;
        if (store.ContainsKey("theme") && Enum.TryParse(store.GetString("theme", "System"), ignoreCase: true, out ThemeMode theme) && Enum.IsDefined(theme))
            Theme = theme;
        CloseToTray = store.GetBool("closeToTray", true);
        SystemTrayIcon = store.GetBool("systemTrayIcon", false);
        SilentStart = store.GetBool("silentStart", false);
        if (store.ContainsKey("retentionDays") && Enum.IsDefined((RetentionOption)store.GetInt("retentionDays", 180)))
            Retention = (RetentionOption)store.GetInt("retentionDays", 180);
        if (store.ContainsKey("hotkey")) Hotkey = store.GetString("hotkey", Services.Hotkeys.DefaultGestureText) ?? Services.Hotkeys.DefaultGestureText;
        RecordKeyboard = store.GetBool("recordKeyboard", true);
        RecordMouse = store.GetBool("recordMouse", true);
        IdleGapMinutes = Math.Clamp(store.GetInt("idleGapMinutes", 5), 1, 120);
        Animations = store.GetBool("animations", true);
        UiScale = Services.UiScale.Normalize(store.GetInt("uiScale", Services.UiScale.Default));
        _excludedApps.Clear();
        string excluded = store.GetString("excludedApps", "") ?? "";
        foreach (string part in excluded.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (!_excludedApps.Exists(a => string.Equals(a, part, StringComparison.OrdinalIgnoreCase)))
                _excludedApps.Add(part);
    }

    public void Update(Action<AppPreferences> mutate, Action<PreferencesStore> persist)
    {
        mutate(this);
        persist(_store ?? throw new InvalidOperationException("Preferences store is not attached."));
        _store?.Flush();
        Changed?.Invoke();
    }

    public void SetTheme(ThemeMode mode) => Update(p => p.Theme = mode, s => s.SetString("theme", mode.ToString()));

    public void SetCloseToTray(bool value) => Update(p => p.CloseToTray = value, s => s.SetBool("closeToTray", value));

    public void SetSystemTrayIcon(bool value) => Update(p => p.SystemTrayIcon = value, s => s.SetBool("systemTrayIcon", value));

    public void SetSilentStart(bool value) => Update(p => p.SilentStart = value, s => s.SetBool("silentStart", value));

    public void SetRetention(RetentionOption option) => Update(p => p.Retention = option, s => s.SetInt("retentionDays", (int)option));

    public void SetHotkey(string gestureText) => Update(p => p.Hotkey = gestureText ?? "", s => s.SetString("hotkey", gestureText ?? ""));

    public void SetRecordKeyboard(bool value) => Update(p => p.RecordKeyboard = value, s => s.SetBool("recordKeyboard", value));

    public void SetRecordMouse(bool value) => Update(p => p.RecordMouse = value, s => s.SetBool("recordMouse", value));

    public void SetAnimations(bool value) => Update(p => p.Animations = value, s => s.SetBool("animations", value));

    public void SetUiScale(int percent)
    {
        int normalized = Services.UiScale.Normalize(percent);
        if (normalized == UiScale) return;
        Update(p => p.UiScale = normalized, s => s.SetInt("uiScale", normalized));
    }

    public void SetIdleGapMinutes(int minutes)
    {
        int clamped = Math.Clamp(minutes, 1, 120);
        Update(p => p.IdleGapMinutes = clamped, s => s.SetInt("idleGapMinutes", clamped));
    }

    public bool AddExcludedApp(string processName)
    {
        string name = NormalizeAppName(processName);
        if (name.Length == 0) return false;
        if (_excludedApps.Exists(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase))) return false;
        Update(p => p._excludedApps.Add(name), s => s.SetString("excludedApps", string.Join(';', _excludedApps)));
        return true;
    }

    public void RemoveExcludedApp(string processName)
    {
        int removed = _excludedApps.RemoveAll(a => string.Equals(a, processName, StringComparison.OrdinalIgnoreCase));
        if (removed == 0) return;
        Update(p => { }, s => s.SetString("excludedApps", string.Join(';', _excludedApps)));
    }

    public void RaiseChanged() => Changed?.Invoke();

    public static string NormalizeAppName(string? name)
    {
        string trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0) return "";
        if (!trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) trimmed += ".exe";
        return trimmed;
    }
}
