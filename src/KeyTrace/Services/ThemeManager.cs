using AwAUI.Platform;
using AwAUI.UI;
using KeyTrace.Native;
using Microsoft.Win32;

namespace KeyTrace.Services;

/// <summary>应用主题：在根元素上切换像素风浅色 / 深色调色板（跟随系统 / 浅色 / 深色），原生窗口外观由 AwAUI 跨平台同步。</summary>
public static class ThemeManager
{
    static IAppearancePreference? s_appearance;

    /// <summary>系统深浅色偏好发生变化（来自 <see cref="IAppearancePreference"/>）。</summary>
    public static event Action? SystemThemeChanged;

    /// <summary>接入系统外观偏好；传入 null 解除。</summary>
    public static void AttachAppearance(IAppearancePreference? appearance)
    {
        if (ReferenceEquals(s_appearance, appearance)) return;
        if (s_appearance is not null) s_appearance.PrefersDarkChanged -= OnPrefersDarkChanged;
        s_appearance = appearance;
        if (s_appearance is not null)
        {
            s_appearance.PrefersDarkChanged += OnPrefersDarkChanged;
            // 窗口出现前界面按兜底值渲染，接入后立即通知重新应用主题
            SystemThemeChanged?.Invoke();
        }
    }

    static void OnPrefersDarkChanged(bool _) => SystemThemeChanged?.Invoke();

    /// <summary>接入系统外观偏好：macOS 直接观察 NSApplication，Windows 取自窗口；窗口未提供特性时保留已有偏好。</summary>
    public static void AttachFromWindow(Window? window)
    {
        if (OperatingSystem.IsMacOS())
        {
            // 无头渲染没有 NSApplication 窗口，不跟随系统
            if (window is not null) AttachAppearance(MacAppearance.Observe());
            return;
        }
        if (window?.Host?.Window.GetFeature<IAppearancePreference>() is { } appearance)
            AttachAppearance(appearance);
    }

    public static void Apply(UIRoot? root, ThemeMode mode)
    {
        if (root is null) return;
        bool dark = IsDark(mode);
        root.RootElement.SetAttributeOverride("data-kt-theme", dark ? "dark" : "light");
        root.RootElement.SetAttributeOverride("data-aw-theme", null);
        root.RootElement.SetStyleOverride("font-family", AppFonts.Stack);
        root.RootElement.SetStyleOverride("color-scheme", dark ? "dark" : "light");
    }

    /// <summary>同步原生窗口主题（AwAUI 跨平台 Window.Theme：Win10/11 DWM 深浅色与系统菜单、macOS NSWindow.appearance 等）。</summary>
    public static void ApplyWindowChrome(Window? window, ThemeMode mode)
    {
        if (window is null) return;
        window.Theme = IsDark(mode) ? WindowTheme.Dark : WindowTheme.Light;
    }

    public static bool IsDark(ThemeMode mode) => mode switch
    {
        ThemeMode.Dark => true,
        ThemeMode.Light => false,
        _ => ResolveSystemDark(),
    };

    public static bool ResolveSystemDark()
    {
        if (s_appearance is not null) return s_appearance.PrefersDark;
        // 窗口尚未出现、AwAUI 外观偏好未接入时，Windows 上读取注册表兜底；其余平台退回浅色，接入偏好后会经 SystemThemeChanged 纠正
        if (OperatingSystem.IsWindows())
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", writable: false);
                if (key?.GetValue("AppsUseLightTheme") is int value) return value == 0;
            }
            catch
            {
                // 读取失败时退回浅色
            }
        }
        return false;
    }
}
