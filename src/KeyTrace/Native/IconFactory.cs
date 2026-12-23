using AwAUI;
using AwAUI.Graphics;

namespace KeyTrace.Native;

public enum AppIconState
{
    Active,
    Paused,
    Warning,
}

/// <summary>品牌应用 / 托盘图标：键帽极光底板 + K 形轨迹徽标 + 状态角标，用解析式 SDF 直接光栅化（不依赖任何图片资源）。</summary>
public static class AppIconFactory
{
    public static Bitmap CreateAppIcon() => RenderBitmap(64, AppIconState.Active, withBadge: false);

    public static Bitmap CreateTrayIcon(AppIconState state) => RenderBitmap(64, state, withBadge: true);

    /// <summary>托盘图标（带状态角标）的直通 RGBA 像素，供原生托盘 HICON 使用。</summary>
    public static byte[] RenderTrayIconRgba(AppIconState state, int size)
        => Render(Math.Clamp(size, 16, 256), state, withBadge: true);

    /// <summary>图标直通 RGBA 像素，可指定尺寸、状态与是否带角标，用于品牌素材与托盘图标导出。</summary>
    public static byte[] RenderIconRgba(AppIconState state, int size, bool withBadge = false)
        => Render(Math.Clamp(size, 16, 1024), state, withBadge);

    /// <summary>应用图标（无状态角标）的直通 RGBA 像素，可渲染任意尺寸用于品牌素材导出。</summary>
    public static byte[] RenderAppIconRgba(int size)
        => Render(Math.Clamp(size, 16, 1024), AppIconState.Active, withBadge: false);

    static Bitmap RenderBitmap(int size, AppIconState state, bool withBadge)
        => Bitmap.FromRgbaUnpremultiplied(Render(size, state, withBadge), new PixelSize(size, size));

    static byte[] Render(int size, AppIconState state, bool withBadge)
    {
        float scale = size / 64f;
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = (x + 0.5f) / scale;
                float py = (y + 0.5f) / scale;
                float r = 0, g = 0, b = 0, a = 0;
                Shade(state, px, py, scale, withBadge, ref r, ref g, ref b, ref a);
                int i = (y * size + x) * 4;
                rgba[i] = ToByte(r);
                rgba[i + 1] = ToByte(g);
                rgba[i + 2] = ToByte(b);
                rgba[i + 3] = ToByte(a);
            }
        }
        return rgba;
    }

    static void Shade(AppIconState state, float px, float py, float scale, bool badge, ref float r, ref float g, ref float b, ref float a)
    {
        float tileCov = Cov(SdRoundBox(px, py, 32f, 32f, 29.5f, 29.5f, 15f), scale);
        if (tileCov > 0f)
        {
            Palette pal = Palette.For(state);

            // 135° 极光渐变底板
            float t = Math.Clamp(((px - 2.5f) + (py - 2.5f)) / 118f, 0f, 1f);
            (float R, float G, float B) c0 = pal.Top, c1 = pal.Mid, c2 = pal.Bottom;
            float tr, tg, tb;
            if (t < 0.48f)
            {
                float k = t / 0.48f;
                tr = c0.R + (c1.R - c0.R) * k; tg = c0.G + (c1.G - c0.G) * k; tb = c0.B + (c1.B - c0.B) * k;
            }
            else
            {
                float k = (t - 0.48f) / 0.52f;
                tr = c1.R + (c2.R - c1.R) * k; tg = c1.G + (c2.G - c1.G) * k; tb = c1.B + (c2.B - c1.B) * k;
            }
            float ta = 1f;

            // 左上高光
            float gloss = Radial(px - 15f, py - 13f, 46f);
            Over(ref tr, ref tg, ref tb, ref ta, 1f, 1f, 1f, pal.Gloss * gloss);

            // 右下极光粉反射、右上极光青点缀
            if (pal.Bounce > 0f)
                Over(ref tr, ref tg, ref tb, ref ta, 0xFF / 255f, 0x6F / 255f, 0xD6 / 255f, pal.Bounce * Radial(px - 55f, py - 56f, 34f));
            if (pal.Aqua > 0f)
                Over(ref tr, ref tg, ref tb, ref ta, 0x7D / 255f, 0xE8 / 255f, 0xFF / 255f, pal.Aqua * Radial(px - 54f, py - 9f, 26f));

            // 键帽底边暗部
            Over(ref tr, ref tg, ref tb, ref ta, 0.05f, 0.02f, 0.18f, 0.24f * Smooth(48f, 62f, py));

            // 键帽顶面内嵌高光与下沿倒角
            float dFace = SdRoundBox(px, py, 32f, 31.4f, 24.9f, 24.9f, 11.5f);
            Over(ref tr, ref tg, ref tb, ref ta, 1f, 1f, 1f, 0.07f * Cov(dFace, scale));
            float lip = Math.Clamp(1f - MathF.Abs(dFace + 0.6f) / 0.9f, 0f, 1f);
            Over(ref tr, ref tg, ref tb, ref ta, 1f, 1f, 1f, 0.16f * lip * Smooth(30f, 52f, py));

            // 带状态角标时徽标整体略缩小并左上偏移，为角标留位
            float dx = badge ? -2.2f : 0f;
            float dy = badge ? -1.8f : 0f;
            float gs = badge ? 0.90f : 1f;
            float GX(float x) => 32f + (x - 32f) * gs + dx;
            float GY(float y) => 32f + (y - 32f) * gs + dy;
            float R = 3.8f * gs;

            // K 形轨迹徽标：竖干 + 折线右臂
            float stemD = SdSegment(px, py, GX(21.2f), GY(15.8f), GX(21.2f), GY(48.2f), R);
            float armAD = SdSegment(px, py, GX(42.8f), GY(15.6f), GX(26.8f), GY(32.0f), R);
            float armBD = SdSegment(px, py, GX(26.8f), GY(32.0f), GX(43.0f), GY(48.4f), R);
            float glyphCov = Cov(MathF.Min(stemD, MathF.Min(armAD, armBD)), scale);
            if (glyphCov > 0f)
            {
                float k = Math.Clamp((py - 12f) / 40f, 0f, 1f);
                Over(ref tr, ref tg, ref tb, ref ta, 1f, 0.99f - 0.05f * k, 1f - 0.02f * k, 0.985f * glyphCov);
            }

            // 轨迹节点：白环 + 粉芯
            float ex = GX(43.0f), ey = GY(48.4f);
            float nodeCov = Cov(SdCircle(px, py, ex, ey, 4.55f * gs), scale);
            if (nodeCov > 0f) Over(ref tr, ref tg, ref tb, ref ta, 1f, 1f, 1f, 0.985f * nodeCov);
            float coreCov = Cov(SdCircle(px, py, ex, ey, 2.45f * gs), scale);
            if (coreCov > 0f) Over(ref tr, ref tg, ref tb, ref ta, pal.Core.R, pal.Core.G, pal.Core.B, 0.985f * coreCov);

            r = tr; g = tg; b = tb; a = ta * tileCov;
        }

        if (badge)
        {
            float bx = px - 50.5f, by = py - 50.5f;
            float d = MathF.Sqrt(bx * bx + by * by);
            float ring = Cov(d - 10.8f, scale);
            if (ring > 0f) Over(ref r, ref g, ref b, ref a, 1f, 1f, 1f, ring);
            float dot = Cov(d - 7.4f, scale);
            if (dot > 0f)
            {
                (float R, float G, float B) bc = Palette.For(state).Badge;
                Over(ref r, ref g, ref b, ref a, bc.R, bc.G, bc.B, dot);
            }
        }
    }

    readonly record struct Palette(
        (float R, float G, float B) Top, (float R, float G, float B) Mid, (float R, float G, float B) Bottom,
        (float R, float G, float B) Core, (float R, float G, float B) Badge,
        float Gloss, float Bounce, float Aqua)
    {
        public static Palette For(AppIconState state) => state switch
        {
            AppIconState.Paused => new Palette(
                (0x64 / 255f, 0x74 / 255f, 0x8B / 255f), (0x5A / 255f, 0x69 / 255f, 0x7E / 255f), (0x47 / 255f, 0x55 / 255f, 0x69 / 255f),
                (0xFB / 255f, 0xBF / 255f, 0x24 / 255f), (0xF5 / 255f, 0x9E / 255f, 0x0B / 255f),
                0.20f, 0f, 0f),
            AppIconState.Warning => new Palette(
                (0xF5 / 255f, 0x9E / 255f, 0x0B / 255f), (0xD9 / 255f, 0x77 / 255f, 0x06 / 255f), (0xB4 / 255f, 0x53 / 255f, 0x09 / 255f),
                (0xEF / 255f, 0x44 / 255f, 0x44 / 255f), (0xEF / 255f, 0x44 / 255f, 0x44 / 255f),
                0.26f, 0f, 0f),
            _ => new Palette(
                (0x8B / 255f, 0x5C / 255f, 0xF6 / 255f), (0x6D / 255f, 0x3B / 255f, 0xFF / 255f), (0xC0 / 255f, 0x4B / 255f, 0xFF / 255f),
                (0xFF / 255f, 0x4F / 255f, 0xC8 / 255f), (0x22 / 255f, 0xC5 / 255f, 0x5E / 255f),
                0.30f, 0.42f, 0.22f),
        };
    }

    static byte ToByte(float v) => (byte)MathF.Round(Math.Clamp(v, 0f, 1f) * 255f);

    static float Radial(float dx, float dy, float radius)
    {
        float d = MathF.Sqrt(dx * dx + dy * dy) / radius;
        float k = Math.Clamp(1f - d, 0f, 1f);
        return k * k;
    }

    static float Smooth(float e0, float e1, float x)
    {
        float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    static float Cov(float d, float scale) => Math.Clamp(0.5f - d * scale, 0f, 1f);

    static float SdRoundBox(float px, float py, float cx, float cy, float halfW, float halfH, float radius)
    {
        float qx = MathF.Abs(px - cx) - (halfW - radius);
        float qy = MathF.Abs(py - cy) - (halfH - radius);
        float ax = MathF.Max(qx, 0f);
        float ay = MathF.Max(qy, 0f);
        return MathF.Sqrt(ax * ax + ay * ay) + MathF.Min(MathF.Max(qx, qy), 0f) - radius;
    }

    static float SdSegment(float px, float py, float ax, float ay, float bx, float by, float r)
    {
        float pax = px - ax, pay = py - ay, bax = bx - ax, bay = by - ay;
        float h = Math.Clamp((pax * bax + pay * bay) / MathF.Max(bax * bax + bay * bay, 1e-6f), 0f, 1f);
        float dx = pax - bax * h, dy = pay - bay * h;
        return MathF.Sqrt(dx * dx + dy * dy) - r;
    }

    static float SdCircle(float px, float py, float cx, float cy, float r)
    {
        float dx = px - cx, dy = py - cy;
        return MathF.Sqrt(dx * dx + dy * dy) - r;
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
