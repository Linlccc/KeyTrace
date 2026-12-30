using System.Globalization;
using System.Text;
using AwAUI.Platform;

namespace KeyTrace.Services;

/// <summary>全局快捷键组合的解析、校验与显示格式化。</summary>
public static class Hotkeys
{
    public const string DefaultGestureText = "Control+Alt+KeyP";

    public static bool TryParse(string? text, out GlobalHotKeyGesture gesture)
        => TryParse(text, out gesture, out _);

    public static bool TryParse(string? text, out GlobalHotKeyGesture gesture, out HotkeyParseResult result)
    {
        gesture = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            result = HotkeyParseResult.Empty;
            return false;
        }
        KeyModifiers modifiers = KeyModifiers.None;
        PhysicalKey key = PhysicalKey.Unknown;
        foreach (string part in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control":
                    modifiers |= KeyModifiers.Control;
                    continue;
                case "alt" or "option":
                    modifiers |= KeyModifiers.Alt;
                    continue;
                case "shift":
                    modifiers |= KeyModifiers.Shift;
                    continue;
                case "meta" or "win" or "cmd" or "command":
                    modifiers |= KeyModifiers.Meta;
                    continue;
            }
            if (key != PhysicalKey.Unknown)
            {
                result = HotkeyParseResult.Invalid;
                return false;
            }
            if (!Enum.TryParse(part, ignoreCase: true, out key) || char.IsAsciiDigit(part[0]) || part[0] == '-')
            {
                result = HotkeyParseResult.Invalid;
                return false;
            }
        }
        if (modifiers == KeyModifiers.None || key == PhysicalKey.Unknown)
        {
            result = HotkeyParseResult.Invalid;
            return false;
        }
        if (!IsSupportedKey(key))
        {
            result = HotkeyParseResult.UnsupportedKey;
            return false;
        }
        gesture = new GlobalHotKeyGesture(key, modifiers);
        result = HotkeyParseResult.Ok;
        return true;
    }

    public static bool TryFromKeyEvent(PhysicalKey key, KeyModifiers modifiers, out GlobalHotKeyGesture gesture)
    {
        gesture = default;
        KeyModifiers primary = modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Meta);
        if (primary == KeyModifiers.None || !IsSupportedKey(key)) return false;
        gesture = new GlobalHotKeyGesture(key, primary);
        return true;
    }

    static bool IsFunctionKey(PhysicalKey key) => key is (>= PhysicalKey.F1 and <= PhysicalKey.F12) or (>= PhysicalKey.F13 and <= PhysicalKey.F24);

    /// <summary>Meta 修饰键在各平台的显示名称（macOS 为 Cmd，其余为 Win）。</summary>
    public static string MetaModifierLabel => OperatingSystem.IsMacOS() ? "Cmd" : "Win";

    /// <summary>窗口内组合键的主修饰键（macOS 为 Cmd，其余为 Ctrl）。</summary>
    public static string PrimaryModifierLabel => OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";

    /// <summary>Alt 修饰键在各平台的显示名称（macOS 为 Option，其余为 Alt）。</summary>
    public static string AltModifierLabel => OperatingSystem.IsMacOS() ? "Option" : "Alt";

    /// <summary>与 AwAUI 全局快捷键服务（Win32 RegisterHotKey / macOS Carbon / X11 与 Portal）一致的可注册按键范围。</summary>
    public static bool IsSupportedKey(PhysicalKey key) => IsSupportedKey(key, OperatingSystem.IsMacOS());

    internal static bool IsSupportedKey(PhysicalKey key, bool isMacOS)
    {
        // macOS Carbon 热键不支持 F13–F24 以及 Insert / PrintScreen / Pause
        if (isMacOS && (key is (>= PhysicalKey.F13 and <= PhysicalKey.F24) || key is PhysicalKey.Insert or PhysicalKey.PrintScreen or PhysicalKey.Pause))
            return false;
        return IsFunctionKey(key)
            || key is (>= PhysicalKey.KeyA and <= PhysicalKey.KeyZ)
                or (>= PhysicalKey.Digit0 and <= PhysicalKey.Digit9)
                or PhysicalKey.Space or PhysicalKey.Enter or PhysicalKey.Tab or PhysicalKey.Escape or PhysicalKey.Backspace
                or PhysicalKey.Delete or PhysicalKey.Insert or PhysicalKey.Home or PhysicalKey.End
                or PhysicalKey.PageUp or PhysicalKey.PageDown
                or PhysicalKey.ArrowLeft or PhysicalKey.ArrowUp or PhysicalKey.ArrowRight or PhysicalKey.ArrowDown
                or PhysicalKey.PrintScreen or PhysicalKey.Pause
                or PhysicalKey.Minus or PhysicalKey.Equal or PhysicalKey.BracketLeft or PhysicalKey.BracketRight
                or PhysicalKey.Backslash or PhysicalKey.Semicolon or PhysicalKey.Quote or PhysicalKey.Backquote
                or PhysicalKey.Comma or PhysicalKey.Period or PhysicalKey.Slash;
    }

    /// <summary>例如 “Ctrl + Alt + P”。</summary>
    public static string Format(GlobalHotKeyGesture gesture)
    {
        StringBuilder sb = new();
        if ((gesture.Modifiers & KeyModifiers.Control) != 0) sb.Append("Ctrl + ");
        if ((gesture.Modifiers & KeyModifiers.Alt) != 0) sb.Append(AltModifierLabel).Append(" + ");
        if ((gesture.Modifiers & KeyModifiers.Shift) != 0) sb.Append("Shift + ");
        if ((gesture.Modifiers & KeyModifiers.Meta) != 0) sb.Append(MetaModifierLabel).Append(" + ");
        return sb.Append(KeyLabel(gesture.Key)).ToString();
    }

    /// <summary>把偏好里保存的快捷键文本格式化为可读文本；空字符串或非法值返回 null。</summary>
    public static string? FormatText(string? gestureText)
        => TryParse(gestureText, out GlobalHotKeyGesture gesture) ? Format(gesture) : null;

    public static string KeyLabel(PhysicalKey key)
    {
        if (key is >= PhysicalKey.KeyA and <= PhysicalKey.KeyZ) return ((char)('A' + (key - PhysicalKey.KeyA))).ToString();
        if (key is >= PhysicalKey.Digit0 and <= PhysicalKey.Digit9) return ((char)('0' + (key - PhysicalKey.Digit0))).ToString();
        if (key is >= PhysicalKey.F1 and <= PhysicalKey.F12) return "F" + (key - PhysicalKey.F1 + 1).ToString(CultureInfo.InvariantCulture);
        if (key is >= PhysicalKey.F13 and <= PhysicalKey.F24) return "F" + (key - PhysicalKey.F13 + 13).ToString(CultureInfo.InvariantCulture);
        return key switch
        {
            PhysicalKey.Space => "Space",
            PhysicalKey.Enter => "Enter",
            PhysicalKey.Tab => "Tab",
            PhysicalKey.Escape => "Esc",
            PhysicalKey.Backspace => "Backspace",
            PhysicalKey.Delete => "Delete",
            PhysicalKey.Insert => "Insert",
            PhysicalKey.Home => "Home",
            PhysicalKey.End => "End",
            PhysicalKey.PageUp => "PgUp",
            PhysicalKey.PageDown => "PgDn",
            PhysicalKey.ArrowLeft => "←",
            PhysicalKey.ArrowUp => "↑",
            PhysicalKey.ArrowRight => "→",
            PhysicalKey.ArrowDown => "↓",
            PhysicalKey.PrintScreen => "PrtSc",
            PhysicalKey.Pause => "Pause",
            PhysicalKey.Minus => "-",
            PhysicalKey.Equal => "=",
            PhysicalKey.BracketLeft => "[",
            PhysicalKey.BracketRight => "]",
            PhysicalKey.Backslash => "\\",
            PhysicalKey.Semicolon => ";",
            PhysicalKey.Quote => "'",
            PhysicalKey.Backquote => "`",
            PhysicalKey.Comma => ",",
            PhysicalKey.Period => ".",
            PhysicalKey.Slash => "/",
            _ => key.ToString(),
        };
    }

    /// <summary>修饰位（<see cref="KeyMods"/>）转为可读文本，例如“Ctrl + Shift”。</summary>
    public static string ModifierText(int mods)
    {
        List<string> parts = [with(capacity: 4)];
        if ((mods & KeyMods.Ctrl) != 0) parts.Add("Ctrl");
        if ((mods & KeyMods.Alt) != 0) parts.Add(AltModifierLabel);
        if ((mods & KeyMods.Shift) != 0) parts.Add("Shift");
        if ((mods & KeyMods.Meta) != 0) parts.Add(MetaModifierLabel);
        return string.Join(" + ", parts);
    }
}

/// <summary>快捷键文本解析结果。</summary>
public enum HotkeyParseResult
{
    Ok,
    Empty,
    Invalid,
    UnsupportedKey,
}
