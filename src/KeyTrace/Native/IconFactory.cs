using AwAUI;
using AwAUI.Graphics;

namespace KeyTrace.Native;

public enum AppIconState
{
    Active,
    Paused,
    Warning,
}

/// <summary>品牌应用 / 托盘图标：16×16 像素键帽 + K 形轨迹 + 状态角标，按整数倍最近邻放大（不依赖任何图片资源）。</summary>
public static class AppIconFactory
{
    const int Grid = 16;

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
        (uint tile, uint hi, uint lo, uint badge) = Palette(state);
        uint ink = 0x1a1a2e, paper = 0xf4f1e8;

        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            int gy = Math.Min(Grid - 1, y * Grid / size);
            for (int x = 0; x < size; x++)
            {
                int gx = Math.Min(Grid - 1, x * Grid / size);
                uint rgb = Sample(gx, gy, withBadge, tile, hi, lo, badge, ink, paper);
                int i = (y * size + x) * 4;
                rgba[i] = (byte)(rgb >> 16);
                rgba[i + 1] = (byte)(rgb >> 8);
                rgba[i + 2] = (byte)rgb;
                rgba[i + 3] = 255;
            }
        }
        return rgba;
    }

    static uint Sample(int x, int y, bool badge, uint tile, uint hi, uint lo, uint badgeColor, uint ink, uint paper)
    {
        // 外框与键帽内沿：1px 墨线 + 左上亮边 / 右下暗边
        if (x == 0 || y == 0 || x == Grid - 1 || y == Grid - 1) return ink;
        if (x == 1 || y == 1) return hi;
        if (x == Grid - 2 || y == Grid - 2) return lo;

        // K 形轨迹（2px 竖干 + 折线右臂）；带角标时整体左上让位
        int ox = badge ? 2 : 4;
        int oy = badge ? 2 : 3;
        int lx = x - ox;
        int ly = y - oy;
        if (lx >= 0 && lx <= 7 && ly >= 0 && ly <= 8)
        {
            bool stem = lx <= 1;
            if (ly <= 4)
            {
                int upperStart = 2 + (4 - ly);
                if (lx >= upperStart && lx <= upperStart + 1) return ink;
            }
            else
            {
                int lowerStart = 2 + (ly - 4);
                if (lx >= lowerStart && lx <= lowerStart + 1) return ink;
            }
            if (stem) return ink;
        }

        // 轨迹节点：右下角 2×2 纸色方块
        int nx = badge ? 8 : 11;
        int ny = badge ? 8 : 10;
        if (x >= nx && x <= nx + 1 && y >= ny && y <= ny + 1) return paper;

        // 状态角标：右下 6×6 方块（1px 墨框 + 4×4 状态色）
        if (badge && x >= 10 && y >= 10)
        {
            bool border = x == 10 || y == 10 || x == 15 || y == 15;
            return border ? ink : badgeColor;
        }

        return tile;
    }

    static (uint Tile, uint Hi, uint Lo, uint Badge) Palette(AppIconState state) => state switch
    {
        AppIconState.Paused => (0x6fb7a5, 0xbfe3d0, 0x3d8078, 0xf2c14e),
        AppIconState.Warning => (0xf2c14e, 0xffe6a3, 0xc98a3a, 0xe86a5a),
        _ => (0xe86a5a, 0xffb08a, 0xb23a48, 0x94b86a),
    };
}
