using AwAUI.Platform;
using KeyTrace.Services;
using Xunit;

namespace KeyTrace.Tests;

public sealed class HotkeysTests
{
    static string Platform(string text) => text.Replace("Win", Hotkeys.MetaModifierLabel).Replace("Alt", Hotkeys.AltModifierLabel);

    [Fact]
    public void DefaultGesture_ParsesAndFormats()
    {
        Assert.True(Hotkeys.TryParse(Hotkeys.DefaultGestureText, out GlobalHotKeyGesture gesture));
        Assert.Equal(PhysicalKey.KeyP, gesture.Key);
        Assert.Equal(KeyModifiers.Control | KeyModifiers.Alt, gesture.Modifiers);
        Assert.Equal(Platform("Ctrl + Alt + P"), Hotkeys.Format(gesture));
        Assert.Equal(Platform("Ctrl + Alt + P"), Hotkeys.FormatText(Hotkeys.DefaultGestureText));
    }

    [Theory]
    [InlineData("ctrl+shift+keyk", PhysicalKey.KeyK, KeyModifiers.Control | KeyModifiers.Shift, "Ctrl + Shift + K")]
    [InlineData("Alt + F5", PhysicalKey.F5, KeyModifiers.Alt, "Alt + F5")]
    [InlineData("option+keyk", PhysicalKey.KeyK, KeyModifiers.Alt, "Alt + K")]
    [InlineData("Win+Space", PhysicalKey.Space, KeyModifiers.Meta, "Win + Space")]
    [InlineData("meta+digit3", PhysicalKey.Digit3, KeyModifiers.Meta, "Win + 3")]
    [InlineData("cmd+keyk", PhysicalKey.KeyK, KeyModifiers.Meta, "Win + K")]
    [InlineData("control+alt+shift+win+escape", PhysicalKey.Escape, KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Meta, "Ctrl + Alt + Shift + Win + Esc")]
    public void TryParse_AcceptsSynonymsAndNormalizes(string text, PhysicalKey key, KeyModifiers mods, string formatted)
    {
        Assert.True(Hotkeys.TryParse(text, out GlobalHotKeyGesture gesture));
        Assert.Equal(key, gesture.Key);
        Assert.Equal(mods, gesture.Modifiers);
        Assert.Equal(Platform(formatted), Hotkeys.Format(gesture));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("KeyA")]
    [InlineData("Ctrl + Alt")]
    [InlineData("Ctrl + NotAKey")]
    [InlineData("Ctrl + A + B")]
    [InlineData("Ctrl + LeftShift")]
    [InlineData("Ctrl + CapsLock")]
    public void TryParse_RejectsInvalidGestures(string? text)
    {
        Assert.False(Hotkeys.TryParse(text, out _));
        Assert.Null(Hotkeys.FormatText(text));
    }

    [Fact]
    public void TryParse_ReportsFailureKind()
    {
        Assert.True(Hotkeys.TryParse("Control+Alt+KeyP", out _, out HotkeyParseResult ok));
        Assert.Equal(HotkeyParseResult.Ok, ok);

        Assert.False(Hotkeys.TryParse("", out _, out HotkeyParseResult empty));
        Assert.Equal(HotkeyParseResult.Empty, empty);

        Assert.False(Hotkeys.TryParse("Ctrl + CapsLock", out _, out HotkeyParseResult unsupported));
        Assert.Equal(HotkeyParseResult.UnsupportedKey, unsupported);

        Assert.False(Hotkeys.TryParse("Ctrl + NotAKey", out _, out HotkeyParseResult invalid));
        Assert.Equal(HotkeyParseResult.Invalid, invalid);

        Assert.False(Hotkeys.TryParse("KeyA", out _, out HotkeyParseResult noModifier));
        Assert.Equal(HotkeyParseResult.Invalid, noModifier);
    }

    [Fact]
    public void TryFromKeyEvent_RequiresModifierAndSupportedKey()
    {
        Assert.False(Hotkeys.TryFromKeyEvent(PhysicalKey.KeyP, KeyModifiers.None, out _));
        Assert.False(Hotkeys.TryFromKeyEvent(PhysicalKey.CapsLock, KeyModifiers.Control, out _));

        Assert.True(Hotkeys.TryFromKeyEvent(PhysicalKey.KeyP, KeyModifiers.Control | KeyModifiers.Alt, out GlobalHotKeyGesture gesture));
        Assert.Equal(Platform("Ctrl + Alt + P"), Hotkeys.Format(gesture));

        Assert.True(Hotkeys.TryFromKeyEvent(PhysicalKey.F12, KeyModifiers.Shift, out GlobalHotKeyGesture f12));
        Assert.Equal("Shift + F12", Hotkeys.Format(f12));
    }

    [Theory]
    [InlineData(PhysicalKey.KeyA, true)]
    [InlineData(PhysicalKey.KeyZ, true)]
    [InlineData(PhysicalKey.Digit0, true)]
    [InlineData(PhysicalKey.Digit9, true)]
    [InlineData(PhysicalKey.F1, true)]
    [InlineData(PhysicalKey.F12, true)]
    [InlineData(PhysicalKey.F13, true)]
    [InlineData(PhysicalKey.F24, true)]
    [InlineData(PhysicalKey.Space, true)]
    [InlineData(PhysicalKey.ArrowUp, true)]
    [InlineData(PhysicalKey.PrintScreen, true)]
    [InlineData(PhysicalKey.CapsLock, false)]
    [InlineData(PhysicalKey.ShiftLeft, false)]
    [InlineData(PhysicalKey.ControlLeft, false)]
    [InlineData(PhysicalKey.Insert, true)]
    [InlineData(PhysicalKey.Numpad5, false)]
    [InlineData(PhysicalKey.Unknown, false)]
    public void IsSupportedKey_MatchesRegisterHotKeyScope(PhysicalKey key, bool expected)
        => Assert.Equal(expected, Hotkeys.IsSupportedKey(key, isMacOS: false));

    [Theory]
    [InlineData(PhysicalKey.KeyK, true)]
    [InlineData(PhysicalKey.F1, true)]
    [InlineData(PhysicalKey.F12, true)]
    [InlineData(PhysicalKey.F13, false)]
    [InlineData(PhysicalKey.F24, false)]
    [InlineData(PhysicalKey.Insert, false)]
    [InlineData(PhysicalKey.PrintScreen, false)]
    [InlineData(PhysicalKey.Pause, false)]
    [InlineData(PhysicalKey.Delete, true)]
    [InlineData(PhysicalKey.CapsLock, false)]
    public void IsSupportedKey_OnMacOS_ExcludesCarbonUnsupportedKeys(PhysicalKey key, bool expected)
        => Assert.Equal(expected, Hotkeys.IsSupportedKey(key, isMacOS: true));

    [Theory]
    [InlineData(PhysicalKey.KeyA, "A")]
    [InlineData(PhysicalKey.Digit5, "5")]
    [InlineData(PhysicalKey.F12, "F12")]
    [InlineData(PhysicalKey.F13, "F13")]
    [InlineData(PhysicalKey.F24, "F24")]
    [InlineData(PhysicalKey.Space, "Space")]
    [InlineData(PhysicalKey.Enter, "Enter")]
    [InlineData(PhysicalKey.Escape, "Esc")]
    [InlineData(PhysicalKey.ArrowUp, "↑")]
    [InlineData(PhysicalKey.ShiftLeft, "ShiftLeft")]
    [InlineData(PhysicalKey.Semicolon, ";")]
    public void KeyLabel_FormatsReadableNames(PhysicalKey key, string expected) => Assert.Equal(expected, Hotkeys.KeyLabel(key));

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "Ctrl + ")]
    [InlineData(2, "Alt + ")]
    [InlineData(3, "Ctrl + Alt + ")]
    [InlineData(4, "Shift + ")]
    [InlineData(5, "Ctrl + Shift + ")]
    [InlineData(8, "Win + ")]
    [InlineData(15, "Ctrl + Alt + Shift + Win + ")]
    public void ComboPrefix_MapsModifierBits(int mods, string expected) => Assert.Equal(Platform(expected), Hotkeys.ComboPrefix(mods));
}
