using System;
using System.Runtime.InteropServices;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Microsoft.Win32;

namespace KeyTraceNext.Services;

/// <summary>应用主题（跟随系统 / 浅色 / 深色）。</summary>
public static class ThemeManager
{
    const uint DwmwaUseImmersiveDarkMode = 20;

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, uint attribute, ref int value, int size);

    public static void Apply(UIRoot? root, ThemeMode mode)
    {
        if (root is null) return;
        FluentThemeVariant variant = mode switch
        {
            ThemeMode.Light => FluentThemeVariant.Light,
            ThemeMode.Dark => FluentThemeVariant.Dark,
            _ => ResolveSystemVariant(),
        };
        FluentTheme.SetVariant(root, variant);
    }

    /// <summary>同步原生标题栏与窗口边框的浅色 / 深色，使应用主题覆盖到整个窗口。</summary>
    public static void ApplyWindowChrome(Window? window, ThemeMode mode)
    {
        if (!OperatingSystem.IsWindows()) return;
        IntPtr hwnd = window?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (hwnd == IntPtr.Zero) return;
        int dark = IsDark(mode) ? 1 : 0;
        try
        {
            _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));
        }
        catch (DllNotFoundException)
        {
            // 非 DWM 环境：标题栏保持系统默认
        }
        catch (EntryPointNotFoundException)
        {
            // 旧版 Windows 不支持该属性
        }
    }

    public static bool IsDark(ThemeMode mode) => mode switch
    {
        ThemeMode.Dark => true,
        ThemeMode.Light => false,
        _ => ResolveSystemVariant() == FluentThemeVariant.Dark,
    };

    public static FluentThemeVariant ResolveSystemVariant()
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", writable: false);
                if (key?.GetValue("AppsUseLightTheme") is int value) return value == 0 ? FluentThemeVariant.Dark : FluentThemeVariant.Light;
            }
            catch
            {
                // 读取失败时退回浅色
            }
        }
        return FluentThemeVariant.Light;
    }
}
