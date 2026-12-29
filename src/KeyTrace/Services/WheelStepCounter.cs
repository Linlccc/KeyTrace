using System.Runtime.InteropServices;
using SharpHook.Data;

namespace KeyTrace.Services;

/// <summary>
/// 把钩子上报的滚轮旋转量换算为整数“格”。各平台单位不同，高精度滚轮与触控板一次只滚动几分之一格，
/// 因此按方向累计不足一格的余量，凑满后才计数；反向滚动时清空余量。
/// </summary>
internal sealed class WheelStepCounter
{
    /// <summary>触控板滚动多少点折算为一格（与常见鼠标滚轮一格的滚动距离相当）。</summary>
    const double TrackpadPointsPerStep = 30;

    double _remainder;

    public int Add(double steps)
    {
        if (steps == 0) return 0;
        if (Math.Sign(steps) != Math.Sign(_remainder)) _remainder = 0;
        _remainder += steps;
        // 1/3 格一类的小数累加后可能略小于整数，留一点容差
        int whole = (int)Math.Truncate(_remainder + Math.Sign(_remainder) * 1e-6);
        _remainder -= whole;
        return whole;
    }

    public void Reset() => _remainder = 0;

    /// <summary>换算单个钩子事件；正负号保持与原始旋转量一致。</summary>
    public static double ToSteps(MouseWheelEventData data)
    {
        if (OperatingSystem.IsMacOS()) return MacSteps(data.Type, data.Rotation, data.Delta);
        bool horizontal = data.Direction == MouseWheelScrollDirection.Horizontal;
        int multiplier = data.Type != MouseWheelScrollType.UnitScroll ? 1 : OperatingSystem.IsWindows() ? WindowsScrollAmount(horizontal) : 3;
        return DetentSteps(data.Rotation, data.Delta, multiplier);
    }

    /// <summary>macOS：滚轮鼠标每格产生一个事件（数值受加速度影响，不能换算）；触控板旋转量 = 点数 × 每行像素数（Delta）。</summary>
    internal static double MacSteps(MouseWheelScrollType type, int rotation, int delta)
        => type == MouseWheelScrollType.UnitScroll ? Math.Sign(rotation) : delta <= 0 ? 0 : rotation / (delta * TrackpadPointsPerStep);

    /// <summary>Windows / Linux：旋转量 = 格数 × Delta（120）× 系统设置的每格滚动行数。</summary>
    internal static double DetentSteps(int rotation, int delta, int multiplier)
        => delta <= 0 ? 0 : (double)rotation / (delta * Math.Max(1, multiplier));

    static int WindowsScrollAmount(bool horizontal)
    {
        const uint SpiGetWheelScrollLines = 0x0068;
        const uint SpiGetWheelScrollChars = 0x006C;
        uint amount = 3;
        return SystemParametersInfoW(horizontal ? SpiGetWheelScrollChars : SpiGetWheelScrollLines, 0, ref amount, 0) != 0 && amount is > 0 and <= 100
            ? (int)amount
            : 3;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    static extern int SystemParametersInfoW(uint action, uint param, ref uint value, uint flags);
}
