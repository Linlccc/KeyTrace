namespace KeyTrace.Models;

/// <summary>组合键修饰位（写入 combo_minute.mods，编号不可更改）：1=Ctrl，2=Alt，4=Shift，8=Meta。</summary>
public static class KeyMods
{
    public const int Ctrl = 1, Alt = 2, Shift = 4, Meta = 8;

    /// <summary>SharpHook 事件掩码与修饰位的对应关系。</summary>
    internal static readonly (EventMask Mask, int Mod)[] Map =
    [
        (EventMask.LeftCtrl | EventMask.RightCtrl, Ctrl),
        (EventMask.LeftAlt | EventMask.RightAlt, Alt),
        (EventMask.LeftShift | EventMask.RightShift, Shift),
        (EventMask.LeftMeta | EventMask.RightMeta, Meta),
    ];

    internal static readonly KeyCode[] ModifierKeys =
    [
        KeyCode.VcLeftShift, KeyCode.VcRightShift, KeyCode.VcLeftControl, KeyCode.VcRightControl,
        KeyCode.VcLeftAlt, KeyCode.VcRightAlt, KeyCode.VcLeftMeta, KeyCode.VcRightMeta,
    ];

    public static bool IsModifierKey(KeyCode key) => Array.IndexOf(ModifierKeys, key) >= 0;

    /// <summary>从事件掩码提取修饰位；修饰键自身不构成组合键，返回 0。</summary>
    public static int FromMask(KeyCode key, int mask)
    {
        if (IsModifierKey(key)) return 0;
        int mods = 0;
        foreach ((EventMask bits, int mod) in Map)
            if ((mask & (int)bits) != 0) mods |= mod;
        return mods;
    }
}
