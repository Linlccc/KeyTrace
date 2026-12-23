using System;
using AwA.Arc;
using AwAUI.Platform;
using AwAUI.UI;
using AwA.Arc.Fonts;
using Microsoft.Win32;

namespace KeyTrace.Services;

/// <summary>应用主题：基于 AwA.Arc 主题系统（跟随系统 / 浅色 / 深色），原生窗口外观由 AwAUI 跨平台同步。</summary>
public static class ThemeManager
{
    static IAppearancePreference? s_appearance;

    /// <summary>系统深浅色偏好发生变化（来自 AwAUI <see cref="IAppearancePreference"/>）。</summary>
    public static event Action? SystemThemeChanged;

    /// <summary>接入 AwAUI 系统外观偏好；传入 null 解除。</summary>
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

    /// <summary>尝试接入挂载在窗口上的系统外观偏好（Windows / macOS）；窗口未提供特性时保留已有偏好。</summary>
    public static void AttachFromWindow(Window? window)
    {
        if (window?.Host?.Window.GetFeature<IAppearancePreference>() is { } appearance)
            AttachAppearance(appearance);
    }

    public static void Apply(UIRoot? root, ThemeMode mode)
    {
        if (root is null) return;
        bool dark = IsDark(mode);
        root.UseArcFonts();
        ArcTheme.Attach(root);
        ArcTheme.Apply(t =>
        {
            t.Dark(dark)
                .Accent(ArcAccentPreset.Violet)
                .Density(ArcDensity.Comfortable)
                .Motion(ArcMotionLevel.Full)
                .UseArcFonts(root.TextEngine?.Fonts);
        });
        root.RootElement.SetStyleOverride("font-family", ArcFonts.GeistFontStack);
    }

    /// <summary>同步原生标题栏与窗口边框的浅色 / 深色（AwAUI 跨平台 Window.Theme：Win10/11 DWM、macOS NSWindow.appearance 等）。</summary>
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
