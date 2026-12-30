using System;
using KeyTrace.Native;

namespace KeyTrace.Preview;

/// <summary>macOS 应用图标：按系统图标网格绘制连续圆角底板（1024 画布中占 824，四周留白并带投影），中间是像素 K。</summary>
internal static class MacAppIcon
{
    const double Canvas = 1024;
    const double Half = 412;
    const double Cell = 54;
    const double ShadowOffset = 10;
    const double ShadowBlur = 28;
    const int Samples = 4;

    public static byte[] Render(int size)
    {
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                double r = 0, g = 0, b = 0, a = 0;
                for (int s = 0; s < Samples * Samples; s++)
                {
                    double px = (x + (s % Samples + 0.5) / Samples) * Canvas / size;
                    double py = (y + (s / Samples + 0.5) / Samples) * Canvas / size;
                    (uint rgb, double alpha) = Sample(px, py);
                    r += (rgb >> 16 & 255) * alpha;
                    g += (rgb >> 8 & 255) * alpha;
                    b += (rgb & 255) * alpha;
                    a += alpha;
                }
                if (a <= 0) continue;
                int i = (y * size + x) * 4;
                rgba[i] = (byte)Math.Round(r / a);
                rgba[i + 1] = (byte)Math.Round(g / a);
                rgba[i + 2] = (byte)Math.Round(b / a);
                rgba[i + 3] = (byte)Math.Round(a * 255 / (Samples * Samples));
            }
        }
        return rgba;
    }

    static (uint Rgb, double Alpha) Sample(double x, double y)
    {
        double dx = x - Canvas / 2, dy = y - Canvas / 2;
        if (EdgeDistance(dx, dy) > 0)
        {
            double fade = 1 - Math.Max(0, EdgeDistance(dx, dy - ShadowOffset)) / ShadowBlur;
            return (0x000000, fade > 0 ? 0.3 * fade * fade : 0);
        }
        int column = (int)Math.Floor(dx / Cell + AppIconFactory.GlyphSize / 2.0);
        int row = (int)Math.Floor(dy / Cell + AppIconFactory.GlyphSize / 2.0);
        if (AppIconFactory.IsTrace(column, row)) return (0x1a1a2e, 1);
        if (AppIconFactory.IsNode(column, row)) return (0xf4f1e8, 1);
        return (Mix(0xf58f78, 0xdb5550, (dy + Half) / (Half * 2)), 1);
    }

    /// <summary>到底板边缘的近似距离，负值在内部；五次超椭圆接近系统图标的连续圆角。</summary>
    static double EdgeDistance(double dx, double dy)
        => (Math.Pow(Math.Pow(Math.Abs(dx) / Half, 5) + Math.Pow(Math.Abs(dy) / Half, 5), 0.2) - 1) * Half;

    static uint Mix(uint from, uint to, double t)
    {
        uint result = 0;
        for (int shift = 16; shift >= 0; shift -= 8)
        {
            double a = from >> shift & 255, b = to >> shift & 255;
            result |= (uint)Math.Round(a + (b - a) * t) << shift;
        }
        return result;
    }
}
