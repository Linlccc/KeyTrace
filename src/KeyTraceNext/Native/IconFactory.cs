using AwAUI;
using AwAUI.Graphics;

namespace KeyTraceNext.Native;

public enum AppIconState
{
    Active,
    Paused,
    Warning,
}

/// <summary>用 4×4 超采样直接光栅化应用 / 托盘图标（不依赖任何图片资源）。</summary>
public static class AppIconFactory
{
    public static Bitmap CreateAppIcon() => RenderBitmap(64, AppIconState.Active, withBadge: false);

    public static Bitmap CreateTrayIcon(AppIconState state) => RenderBitmap(64, state, withBadge: true);

    /// <summary>托盘图标（带状态角标）的直通 RGBA 像素，供原生托盘 HICON 使用。</summary>
    public static byte[] RenderTrayIconRgba(AppIconState state, int size)
        => Render(Math.Clamp(size, 16, 256), state, withBadge: true);

    static Bitmap RenderBitmap(int size, AppIconState state, bool withBadge)
        => Bitmap.FromRgbaUnpremultiplied(Render(size, state, withBadge), new PixelSize(size, size));

    static byte[] Render(int size, AppIconState state, bool withBadge)
    {
        const int SS = 4;
        byte[] rgba = new byte[size * size * 4];
        float scale = size / 64f;

        (float R, float G, float B) top = state switch
        {
            AppIconState.Paused => (0x64, 0x74, 0x8B),
            AppIconState.Warning => (0xF5, 0x9E, 0x0B),
            _ => (0x63, 0x66, 0xF1),
        };
        (float R, float G, float B) bottom = state switch
        {
            AppIconState.Paused => (0x47, 0x55, 0x69),
            AppIconState.Warning => (0xB4, 0x53, 0x09),
            _ => (0x43, 0x38, 0xCA),
        };
        (float R, float G, float B) dot = state switch
        {
            AppIconState.Paused => (0xF5, 0x9E, 0x0B),
            AppIconState.Warning => (0xEF, 0x44, 0x44),
            _ => (0x22, 0xC5, 0x5E),
        };

        ReadOnlySpan<(float X, float Y)> keyCenters =
        [
            (16.5f, 20.5f), (24.25f, 20.5f), (32f, 20.5f), (39.75f, 20.5f), (47.5f, 20.5f),
            (16.5f, 28.5f), (24.25f, 28.5f), (32f, 28.5f), (39.75f, 28.5f), (47.5f, 28.5f),
            (16.5f, 36.5f), (24.25f, 36.5f), (32f, 36.5f), (39.75f, 36.5f), (47.5f, 36.5f),
        ];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float sr = 0, sg = 0, sb = 0, sa = 0;
                for (int sy = 0; sy < SS; sy++)
                {
                    for (int sx = 0; sx < SS; sx++)
                    {
                        float px = (x + (sx + 0.5f) / SS) / scale;
                        float py = (y + (sy + 0.5f) / SS) / scale;
                        float r = 0, g = 0, b = 0, a = 0;

                        if (SdRoundBox(px, py, 32f, 32f, 29.4f, 29.4f, 14f) <= 0f)
                        {
                            float t = Math.Clamp((px + py) / 128f, 0f, 1f);
                            Over(ref r, ref g, ref b, ref a,
                                top.R + (bottom.R - top.R) * t, top.G + (bottom.G - top.G) * t, top.B + (bottom.B - top.B) * t, 1f);

                            bool glyph = false;
                            foreach (var (kx, ky) in keyCenters)
                            {
                                if (SdRoundBox(px, py, kx, ky, 2.7f, 2.45f, 1.3f) <= 0f) { glyph = true; break; }
                            }
                            if (!glyph && SdRoundBox(px, py, 32f, 44.6f, 16.4f, 2.45f, 2.45f) <= 0f) glyph = true;
                            if (glyph) Over(ref r, ref g, ref b, ref a, 1f, 1f, 1f, 0.97f);
                        }

                        if (withBadge)
                        {
                            float bx = px - 50.5f, by = py - 50.5f;
                            float d2 = bx * bx + by * by;
                            if (d2 <= 10.8f * 10.8f) Over(ref r, ref g, ref b, ref a, 1f, 1f, 1f, 1f);
                            if (d2 <= 7.4f * 7.4f) Over(ref r, ref g, ref b, ref a, dot.R, dot.G, dot.B, 1f);
                        }

                        sr += r * a;
                        sg += g * a;
                        sb += b * a;
                        sa += a;
                    }
                }

                int i = (y * size + x) * 4;
                float alpha = sa / (SS * SS);
                if (alpha > 1e-5f)
                {
                    rgba[i] = (byte)MathF.Round(Math.Clamp(sr / sa, 0f, 1f) * 255f);
                    rgba[i + 1] = (byte)MathF.Round(Math.Clamp(sg / sa, 0f, 1f) * 255f);
                    rgba[i + 2] = (byte)MathF.Round(Math.Clamp(sb / sa, 0f, 1f) * 255f);
                    rgba[i + 3] = (byte)MathF.Round(Math.Clamp(alpha, 0f, 1f) * 255f);
                }
            }
        }

        return rgba;
    }

    static float SdRoundBox(float px, float py, float cx, float cy, float halfW, float halfH, float radius)
    {
        float qx = MathF.Abs(px - cx) - (halfW - radius);
        float qy = MathF.Abs(py - cy) - (halfH - radius);
        float ax = MathF.Max(qx, 0f);
        float ay = MathF.Max(qy, 0f);
        return MathF.Sqrt(ax * ax + ay * ay) + MathF.Min(MathF.Max(qx, qy), 0f) - radius;
    }

    static void Over(ref float r, ref float g, ref float b, ref float a, float cr, float cg, float cb, float ca)
    {
        if (ca <= 0f) return;
        float outA = ca + a * (1f - ca);
        if (outA <= 1e-6f) return;
        r = (cr * ca + r * a * (1f - ca)) / outA;
        g = (cg * ca + g * a * (1f - ca)) / outA;
        b = (cb * ca + b * a * (1f - ca)) / outA;
        a = outA;
    }
}
