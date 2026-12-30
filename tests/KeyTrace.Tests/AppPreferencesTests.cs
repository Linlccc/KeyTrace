using AwAUI.Headless;
using AwAUI.Platform;
using KeyTrace.Models;
using KeyTrace.Services;
using Xunit;

namespace KeyTrace.Tests;

public sealed class AppPreferencesTests
{
    [Fact]
    public void Defaults_AreReasonable()
    {
        AppPreferences prefs = new();
        Assert.Equal(ThemeMode.System, prefs.Theme);
        Assert.True(prefs.CloseToTray);
        Assert.False(prefs.SilentStart);
        Assert.False(prefs.SystemTrayIcon);
        Assert.Equal(RetentionOption.Days180, prefs.Retention);
        Assert.Equal(Hotkeys.DefaultGestureText, prefs.Hotkey);
        Assert.True(prefs.RecordKeyboard);
        Assert.True(prefs.RecordMouse);
        Assert.Equal(5, prefs.IdleGapMinutes);
        Assert.Empty(prefs.ExcludedApps);
    }

    [Fact]
    public void Update_WithoutAttachedStore_Throws()
    {
        AppPreferences prefs = new();
        Assert.Throws<System.InvalidOperationException>(() => prefs.SetTheme(ThemeMode.Dark));
    }

    [Fact]
    public void Setters_PersistValuesAndRaiseChanged()
    {
        MemoryPreferencesStore store = new();
        AppPreferences prefs = new();
        prefs.Attach(store);
        int changed = 0;
        prefs.Changed += () => changed++;

        prefs.SetTheme(ThemeMode.Dark);
        prefs.SetCloseToTray(false);
        prefs.SetSilentStart(true);
        prefs.SetSystemTrayIcon(true);
        prefs.SetRetention(RetentionOption.Days30);
        prefs.SetHotkey("Shift+KeyK");
        prefs.SetRecordKeyboard(false);
        prefs.SetRecordMouse(false);
        prefs.SetIdleGapMinutes(15);

        Assert.Equal(9, changed);
        Assert.True(prefs.SystemTrayIcon);
        Assert.True(store.GetBool("systemTrayIcon", false));
        Assert.Equal(ThemeMode.Dark, prefs.Theme);
        Assert.False(prefs.CloseToTray);
        Assert.True(prefs.SilentStart);
        Assert.Equal(RetentionOption.Days30, prefs.Retention);
        Assert.Equal("Shift+KeyK", prefs.Hotkey);
        Assert.False(prefs.RecordKeyboard);
        Assert.False(prefs.RecordMouse);
        Assert.Equal(15, prefs.IdleGapMinutes);

        Assert.Equal("Dark", store.GetString("theme", ""));
        Assert.False(store.GetBool("closeToTray", true));
        Assert.True(store.GetBool("silentStart", false));
        Assert.Equal(30, store.GetInt("retentionDays", 0));
        Assert.Equal("Shift+KeyK", store.GetString("hotkey", ""));
        Assert.False(store.GetBool("recordKeyboard", true));
        Assert.False(store.GetBool("recordMouse", true));
        Assert.Equal(15, store.GetInt("idleGapMinutes", 0));
    }

    [Fact]
    public void SetHotkey_EmptyString_DisablesHotkey()
    {
        MemoryPreferencesStore store = new();
        AppPreferences prefs = new();
        prefs.Attach(store);
        prefs.SetHotkey("");
        Assert.Equal("", prefs.Hotkey);
        Assert.Equal("", store.GetString("hotkey", "unset"));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-10, 1)]
    [InlineData(1, 1)]
    [InlineData(5, 5)]
    [InlineData(120, 120)]
    [InlineData(121, 120)]
    [InlineData(999, 120)]
    public void SetIdleGapMinutes_ClampsToRange(int input, int expected)
    {
        AppPreferences prefs = new();
        prefs.Attach(new MemoryPreferencesStore());
        prefs.SetIdleGapMinutes(input);
        Assert.Equal(expected, prefs.IdleGapMinutes);
    }

    [Theory]
    [InlineData("chrome", "chrome.exe")]
    [InlineData("  chrome.exe  ", "chrome.exe")]
    [InlineData("Chrome.EXE", "Chrome.EXE")]
    [InlineData("KeePass", "KeePass.exe")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void NormalizeAppName_AppendsExe(string? input, string expected) => Assert.Equal(expected, AppPreferences.NormalizeAppName(input));

    [Fact]
    public void ExcludedApps_AddRemoveNormalizeAndDeduplicate()
    {
        MemoryPreferencesStore store = new();
        AppPreferences prefs = new();
        prefs.Attach(store);
        int changed = 0;
        prefs.Changed += () => changed++;

        Assert.True(prefs.AddExcludedApp(" Keepass "));
        Assert.Equal(new[] { "Keepass.exe" }, prefs.ExcludedApps);
        Assert.False(prefs.AddExcludedApp("KEEPASS.EXE"));
        Assert.False(prefs.AddExcludedApp("   "));
        Assert.Equal(1, changed);
        Assert.Equal("Keepass.exe", store.GetString("excludedApps", ""));

        Assert.True(prefs.AddExcludedApp("chrome.exe"));
        Assert.Equal(new[] { "Keepass.exe", "chrome.exe" }, prefs.ExcludedApps);
        Assert.Equal("Keepass.exe;chrome.exe", store.GetString("excludedApps", ""));

        prefs.RemoveExcludedApp("keepass.EXE");
        Assert.Equal(new[] { "chrome.exe" }, prefs.ExcludedApps);
        Assert.Equal("chrome.exe", store.GetString("excludedApps", ""));

        int before = changed;
        prefs.RemoveExcludedApp("not-present.exe");
        Assert.Equal(before, changed);
    }

    [Fact]
    public void Attach_LoadsPersistedValuesAndSanitizes()
    {
        MemoryPreferencesStore store = new();
        store.SetString("theme", "dark");
        store.SetBool("closeToTray", false);
        store.SetBool("silentStart", true);
        store.SetInt("retentionDays", 30);
        store.SetString("hotkey", "Shift+KeyK");
        store.SetBool("recordKeyboard", false);
        store.SetBool("recordMouse", false);
        store.SetInt("idleGapMinutes", 999);
        store.SetString("excludedApps", "chrome.exe; notepad.exe ; CHROME.EXE ;; ");

        AppPreferences prefs = new();
        prefs.Attach(store);

        Assert.Equal(ThemeMode.Dark, prefs.Theme);
        Assert.False(prefs.CloseToTray);
        Assert.True(prefs.SilentStart);
        Assert.Equal(RetentionOption.Days30, prefs.Retention);
        Assert.Equal("Shift+KeyK", prefs.Hotkey);
        Assert.False(prefs.RecordKeyboard);
        Assert.False(prefs.RecordMouse);
        Assert.Equal(120, prefs.IdleGapMinutes);
        Assert.Equal(new[] { "chrome.exe", "notepad.exe" }, prefs.ExcludedApps);
    }

    [Fact]
    public void Attach_IgnoresUnknownValues()
    {
        MemoryPreferencesStore store = new();
        store.SetString("theme", "Neon");
        store.SetInt("retentionDays", 123);
        store.SetString("hotkey", "");
        AppPreferences prefs = new();
        prefs.Attach(store);

        Assert.Equal(ThemeMode.System, prefs.Theme);
        Assert.Equal(RetentionOption.Days180, prefs.Retention);
        Assert.Equal("", prefs.Hotkey);
    }
}
