using KeyTrace.Services;

namespace KeyTrace.Native;

/// <summary>键盘布局上的一个键帽。</summary>
/// <param name="Id">唯一标识（用于 @key 与样式）。</param>
/// <param name="Legend">键帽字符。</param>
/// <param name="WidthUnits">宽度（以标准键宽 1u 为单位）。</param>
/// <param name="HeightUnits">高度（仅小键盘的 + / Enter 为 2u）。</param>
/// <param name="Key">对应的按键。</param>
public sealed record KeyCap(string Id, string Legend, double WidthUnits, KeyCode Key, double HeightUnits = 1, bool IsModifier = false);

/// <summary>功能键行中的一组按键（组之间留有空隙）。</summary>
public sealed record KeyGroup(string Id, IReadOnlyList<KeyCap> Caps);

/// <summary>按键名称与 ANSI 104 键布局目录。</summary>
public static class KeyCatalog
{
    public static string GetKeyName(KeyCode code) => code switch
    {
        KeyCode.VcEscape => "Esc",
        KeyCode.VcSpace => "空格",
        KeyCode.VcEnter => "回车",
        KeyCode.VcBackspace => "退格",
        KeyCode.VcTab => "Tab",
        KeyCode.VcCapsLock => "大写锁定",
        KeyCode.VcBackQuote => "` ~",
        KeyCode.VcMinus => "- _",
        KeyCode.VcEquals => "= +",
        KeyCode.VcOpenBracket => "[ {",
        KeyCode.VcCloseBracket => "] }",
        KeyCode.VcBackslash => "\\ |",
        KeyCode.VcSemicolon => "; :",
        KeyCode.VcQuote => "' \"",
        KeyCode.VcComma => ", <",
        KeyCode.VcPeriod => ". >",
        KeyCode.VcSlash => "/ ?",
        KeyCode.VcLeftShift => "左 Shift",
        KeyCode.VcRightShift => "右 Shift",
        KeyCode.VcLeftControl => "左 Ctrl",
        KeyCode.VcRightControl => "右 Ctrl",
        KeyCode.VcLeftAlt => "左 " + Hotkeys.AltModifierLabel,
        KeyCode.VcRightAlt => "右 " + Hotkeys.AltModifierLabel,
        KeyCode.VcLeftMeta => "左 " + Hotkeys.MetaModifierLabel,
        KeyCode.VcRightMeta => "右 " + Hotkeys.MetaModifierLabel,
        KeyCode.VcContextMenu => "菜单键",
        KeyCode.VcPrintScreen => "PrintScreen",
        KeyCode.VcScrollLock => "ScrollLock",
        KeyCode.VcPause => "Pause",
        KeyCode.VcInsert => "Insert",
        KeyCode.VcDelete => "Delete",
        KeyCode.VcHome => "Home",
        KeyCode.VcEnd => "End",
        KeyCode.VcPageUp => "PageUp",
        KeyCode.VcPageDown => "PageDown",
        KeyCode.VcUp => "↑ 方向键",
        KeyCode.VcDown => "↓ 方向键",
        KeyCode.VcLeft => "← 方向键",
        KeyCode.VcRight => "→ 方向键",
        KeyCode.VcNumLock => "NumLock",
        KeyCode.VcNumPadDivide => "小键盘 /",
        KeyCode.VcNumPadMultiply => "小键盘 *",
        KeyCode.VcNumPadSubtract => "小键盘 -",
        KeyCode.VcNumPadAdd => "小键盘 +",
        KeyCode.VcNumPadEnter => "小键盘 Enter",
        KeyCode.VcNumPadDecimal => "小键盘 .",
        KeyCode.VcNumPad0 => "小键盘 0",
        KeyCode.VcNumPad1 => "小键盘 1",
        KeyCode.VcNumPad2 => "小键盘 2",
        KeyCode.VcNumPad3 => "小键盘 3",
        KeyCode.VcNumPad4 => "小键盘 4",
        KeyCode.VcNumPad5 => "小键盘 5",
        KeyCode.VcNumPad6 => "小键盘 6",
        KeyCode.VcNumPad7 => "小键盘 7",
        KeyCode.VcNumPad8 => "小键盘 8",
        KeyCode.VcNumPad9 => "小键盘 9",
        KeyCode.VcMediaPlay => "媒体播放",
        KeyCode.VcMediaNext => "下一曲",
        KeyCode.VcMediaPrevious => "上一曲",
        KeyCode.VcMediaStop => "媒体停止",
        KeyCode.VcVolumeUp => "音量 +",
        KeyCode.VcVolumeDown => "音量 -",
        KeyCode.VcVolumeMute => "静音",
        KeyCode.VcAppCalculator => "计算器键",
        KeyCode.VcAppMail => "邮件键",
        KeyCode.VcAppBrowser => "浏览器键",
        _ => FallbackName(code),
    };

    static string FallbackName(KeyCode code)
    {
        string raw = code.ToString();
        if (raw.StartsWith("VcNumPad", StringComparison.Ordinal)) return "小键盘 " + raw[8..];
        if (raw.StartsWith("Vc", StringComparison.Ordinal)) return raw[2..];
        return raw;
    }

    public static string GetButtonName(MouseButton button) => button switch
    {
        MouseButton.Button1 => "左键",
        MouseButton.Button2 => "右键",
        MouseButton.Button3 => "中键",
        MouseButton.Button4 => "侧键 1（后退）",
        MouseButton.Button5 => "侧键 2（前进）",
        MouseButton.NoButton => "无",
        _ => button.ToString(),
    };

    public static string GetButtonShortName(MouseButton button) => button switch
    {
        MouseButton.Button1 => "左键",
        MouseButton.Button2 => "右键",
        MouseButton.Button3 => "中键",
        MouseButton.Button4 => "侧键 1",
        MouseButton.Button5 => "侧键 2",
        MouseButton.NoButton => "无",
        _ => button.ToString(),
    };

    public static string GetWheelDirectionName(int delta) => delta >= 0 ? "向上" : "向下";

    static KeyCap Cap(string id, string legend, double width, KeyCode key, bool modifier = false)
        => new(id, legend, width, key, 1, modifier);

    static KeyCap Tall(string id, string legend, KeyCode key)
        => new(id, legend, 1, key, 2, false);

    /// <summary>功能键行（分组渲染，组间留白）。</summary>
    public static IReadOnlyList<KeyGroup> FunctionRow { get; } =
    [
        new("fg-esc", [Cap("esc", "Esc", 1, KeyCode.VcEscape)]),
        new("fg-f1", [Cap("f1", "F1", 1, KeyCode.VcF1), Cap("f2", "F2", 1, KeyCode.VcF2), Cap("f3", "F3", 1, KeyCode.VcF3), Cap("f4", "F4", 1, KeyCode.VcF4)]),
        new("fg-f5", [Cap("f5", "F5", 1, KeyCode.VcF5), Cap("f6", "F6", 1, KeyCode.VcF6), Cap("f7", "F7", 1, KeyCode.VcF7), Cap("f8", "F8", 1, KeyCode.VcF8)]),
        new("fg-f9", [Cap("f9", "F9", 1, KeyCode.VcF9), Cap("f10", "F10", 1, KeyCode.VcF10), Cap("f11", "F11", 1, KeyCode.VcF11), Cap("f12", "F12", 1, KeyCode.VcF12)]),
        new("fg-nav", [Cap("prtsc", "PrtSc", 1, KeyCode.VcPrintScreen), Cap("scrlk", "ScrLk", 1, KeyCode.VcScrollLock), Cap("pause", "Pause", 1, KeyCode.VcPause)]),
    ];

    /// <summary>主键区 5 行（底行修饰键按平台调整：macOS 为 Ctrl / Option / Cmd 顺序）。</summary>
    public static IReadOnlyList<IReadOnlyList<KeyCap>> MainRows { get; } = BuildMainRows();

    static IReadOnlyList<IReadOnlyList<KeyCap>> BuildMainRows()
    {
        List<IReadOnlyList<KeyCap>> rows =
        [
            [
                Cap("bq", "`", 1, KeyCode.VcBackQuote),
                Cap("k1", "1", 1, KeyCode.Vc1), Cap("k2", "2", 1, KeyCode.Vc2), Cap("k3", "3", 1, KeyCode.Vc3), Cap("k4", "4", 1, KeyCode.Vc4),
                Cap("k5", "5", 1, KeyCode.Vc5), Cap("k6", "6", 1, KeyCode.Vc6), Cap("k7", "7", 1, KeyCode.Vc7), Cap("k8", "8", 1, KeyCode.Vc8),
                Cap("k9", "9", 1, KeyCode.Vc9), Cap("k0", "0", 1, KeyCode.Vc0), Cap("minus", "-", 1, KeyCode.VcMinus), Cap("equal", "=", 1, KeyCode.VcEquals),
                Cap("bksp", "Backspace", 2, KeyCode.VcBackspace),
            ],
            [
                Cap("tab", "Tab", 1.5, KeyCode.VcTab),
                Cap("q", "Q", 1, KeyCode.VcQ), Cap("w", "W", 1, KeyCode.VcW), Cap("e", "E", 1, KeyCode.VcE), Cap("r", "R", 1, KeyCode.VcR),
                Cap("t", "T", 1, KeyCode.VcT), Cap("y", "Y", 1, KeyCode.VcY), Cap("u", "U", 1, KeyCode.VcU), Cap("i", "I", 1, KeyCode.VcI),
                Cap("o", "O", 1, KeyCode.VcO), Cap("p", "P", 1, KeyCode.VcP), Cap("lbr", "[", 1, KeyCode.VcOpenBracket), Cap("rbr", "]", 1, KeyCode.VcCloseBracket),
                Cap("bsl", "\\", 1.5, KeyCode.VcBackslash),
            ],
            [
                Cap("caps", "Caps", 1.75, KeyCode.VcCapsLock, modifier: true),
                Cap("a", "A", 1, KeyCode.VcA), Cap("s", "S", 1, KeyCode.VcS), Cap("d", "D", 1, KeyCode.VcD), Cap("f", "F", 1, KeyCode.VcF),
                Cap("g", "G", 1, KeyCode.VcG), Cap("h", "H", 1, KeyCode.VcH), Cap("j", "J", 1, KeyCode.VcJ), Cap("k", "K", 1, KeyCode.VcK),
                Cap("l", "L", 1, KeyCode.VcL), Cap("semi", ";", 1, KeyCode.VcSemicolon), Cap("quote", "'", 1, KeyCode.VcQuote),
                Cap("enter", "Enter", 2.25, KeyCode.VcEnter),
            ],
            [
                Cap("lshift", "Shift", 2.25, KeyCode.VcLeftShift, modifier: true),
                Cap("z", "Z", 1, KeyCode.VcZ), Cap("x", "X", 1, KeyCode.VcX), Cap("c", "C", 1, KeyCode.VcC), Cap("v", "V", 1, KeyCode.VcV),
                Cap("b", "B", 1, KeyCode.VcB), Cap("n", "N", 1, KeyCode.VcN), Cap("m", "M", 1, KeyCode.VcM), Cap("comma", ",", 1, KeyCode.VcComma),
                Cap("period", ".", 1, KeyCode.VcPeriod), Cap("slash", "/", 1, KeyCode.VcSlash),
                Cap("rshift", "Shift", 2.75, KeyCode.VcRightShift, modifier: true),
            ],
            OperatingSystem.IsMacOS()
                ? [
                    Cap("lctrl", "Ctrl", 1.25, KeyCode.VcLeftControl, modifier: true),
                    Cap("lalt", Hotkeys.AltModifierLabel, 1.25, KeyCode.VcLeftAlt, modifier: true),
                    Cap("lwin", Hotkeys.MetaModifierLabel, 1.25, KeyCode.VcLeftMeta, modifier: true),
                    Cap("space", "Space", 6.25, KeyCode.VcSpace),
                    Cap("rwin", Hotkeys.MetaModifierLabel, 1.25, KeyCode.VcRightMeta, modifier: true),
                    Cap("ralt", Hotkeys.AltModifierLabel, 1.25, KeyCode.VcRightAlt, modifier: true),
                    Cap("menu", "Menu", 1.25, KeyCode.VcContextMenu, modifier: true),
                    Cap("rctrl", "Ctrl", 1.25, KeyCode.VcRightControl, modifier: true),
                ]
                : [
                    Cap("lctrl", "Ctrl", 1.25, KeyCode.VcLeftControl, modifier: true),
                    Cap("lwin", "Win", 1.25, KeyCode.VcLeftMeta, modifier: true),
                    Cap("lalt", "Alt", 1.25, KeyCode.VcLeftAlt, modifier: true),
                    Cap("space", "Space", 6.25, KeyCode.VcSpace),
                    Cap("ralt", "Alt", 1.25, KeyCode.VcRightAlt, modifier: true),
                    Cap("rwin", "Win", 1.25, KeyCode.VcRightMeta, modifier: true),
                    Cap("menu", "Menu", 1.25, KeyCode.VcContextMenu, modifier: true),
                    Cap("rctrl", "Ctrl", 1.25, KeyCode.VcRightControl, modifier: true),
                ],
        ];
        return rows;
    }

    /// <summary>编辑键与方向键区 5 行 × 3 列，null 表示空位。</summary>
    public static IReadOnlyList<IReadOnlyList<KeyCap?>> NavRows { get; } =
    [
        [Cap("ins", "Ins", 1, KeyCode.VcInsert), Cap("home", "Home", 1, KeyCode.VcHome), Cap("pgup", "PgUp", 1, KeyCode.VcPageUp)],
        [null, null, null],
        [Cap("del", "Del", 1, KeyCode.VcDelete), Cap("end", "End", 1, KeyCode.VcEnd), Cap("pgdn", "PgDn", 1, KeyCode.VcPageDown)],
        [null, Cap("up", "▲", 1, KeyCode.VcUp), null],
        [Cap("left", "◀", 1, KeyCode.VcLeft), Cap("down", "▼", 1, KeyCode.VcDown), Cap("right", "▶", 1, KeyCode.VcRight)],
    ];

    /// <summary>小键盘主区 5 行 × 3 列。</summary>
    public static IReadOnlyList<IReadOnlyList<KeyCap>> NumpadMainRows { get; } =
    [
        [Cap("nlk", "Num", 1, KeyCode.VcNumLock, modifier: true), Cap("npdiv", "/", 1, KeyCode.VcNumPadDivide), Cap("npmul", "×", 1, KeyCode.VcNumPadMultiply)],
        [Cap("np7", "7", 1, KeyCode.VcNumPad7), Cap("np8", "8", 1, KeyCode.VcNumPad8), Cap("np9", "9", 1, KeyCode.VcNumPad9)],
        [Cap("np4", "4", 1, KeyCode.VcNumPad4), Cap("np5", "5", 1, KeyCode.VcNumPad5), Cap("np6", "6", 1, KeyCode.VcNumPad6)],
        [Cap("np1", "1", 1, KeyCode.VcNumPad1), Cap("np2", "2", 1, KeyCode.VcNumPad2), Cap("np3", "3", 1, KeyCode.VcNumPad3)],
        [Cap("np0", "0", 2, KeyCode.VcNumPad0), Cap("npdot", ".", 1, KeyCode.VcNumPadDecimal)],
    ];

    /// <summary>小键盘右侧的高键列：-（1u）、+（2u）、Enter（2u）。</summary>
    public static IReadOnlyList<KeyCap> NumpadTallColumn { get; } =
    [
        Cap("npmin", "−", 1, KeyCode.VcNumPadSubtract),
        Tall("npplus", "+", KeyCode.VcNumPadAdd),
        Tall("npenter", "Enter", KeyCode.VcNumPadEnter),
    ];

    /// <summary>布局中出现的全部按键。</summary>
    public static IReadOnlyList<KeyCode> LayoutKeys { get; } = CollectLayoutKeys();

    static KeyCode[] CollectLayoutKeys()
    {
        List<KeyCode> keys = [];
        foreach (KeyGroup g in FunctionRow) foreach (KeyCap c in g.Caps) keys.Add(c.Key);
        foreach (IReadOnlyList<KeyCap> row in MainRows) foreach (KeyCap c in row) keys.Add(c.Key);
        foreach (IReadOnlyList<KeyCap?> row in NavRows) foreach (KeyCap? c in row) if (c is not null) keys.Add(c.Key);
        foreach (IReadOnlyList<KeyCap> row in NumpadMainRows) foreach (KeyCap c in row) keys.Add(c.Key);
        foreach (KeyCap c in NumpadTallColumn) keys.Add(c.Key);
        return keys.Distinct().ToArray();
    }
}
