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

    /// <summary>K 形轨迹连同节点所占的格数（正方形边长）。</summary>
    internal const int GlyphSize = 9;

    public static Bitmap CreateAppIcon() => RenderBitmap(64, AppIconState.Active, withBadge: false);

    public static Bitmap CreateTrayIcon(AppIconState state) => RenderBitmap(64, state, withBadge: true);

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
        if (IsTrace(lx, ly)) return ink;
        // 带角标时节点再内收 1 格，避免被角标盖住
        int inset = badge ? 1 : 0;
        if (IsNode(lx + inset, ly + inset)) return paper;

        // 状态角标：右下 6×6 方块（1px 墨框 + 4×4 状态色）
        if (badge && x >= 10 && y >= 10)
        {
            bool border = x == 10 || y == 10 || x == 15 || y == 15;
            return border ? ink : badgeColor;
        }

        return tile;
    }

    /// <summary>K 形轨迹的格子（列、行从 0 起）：2 格宽竖干加折线右臂。</summary>
    internal static bool IsTrace(int column, int row)
    {
        if (column is < 0 or > 7 || row is < 0 or > 8) return false;
        int arm = 2 + Math.Abs(row - 4);
        return column <= 1 || column == arm || column == arm + 1;
    }

    /// <summary>轨迹末端的 2×2 节点。</summary>
    internal static bool IsNode(int column, int row) => column is 7 or 8 && row is 7 or 8;

    /// <summary>macOS 菜单栏的单色模板图标：实心圆角键帽，镂空出状态符号，颜色由系统按菜单栏明暗决定。</summary>
    public static Bitmap CreateTemplateTrayIcon(AppIconState state)
    {
        const int size = 32, samples = 4;
        byte[] rgba = new byte[size * size * 4];
        for (int i = 0; i < size * size; i++)
        {
            int covered = 0;
            for (int s = 0; s < samples * samples; s++)
            {
                // 以 16pt 画布的坐标取样
                double x = (i % size + (s % samples + 0.5) / samples) / 2;
                double y = (i / size + (s / samples + 0.5) / samples) / 2;
                if (InKeycap(x, y) && !InSymbol(state, x, y)) covered++;
            }
            rgba[i * 4 + 3] = (byte)(covered * 255 / (samples * samples));
        }
        return Bitmap.FromRgbaUnpremultiplied(rgba, new PixelSize(size, size));
    }

    static bool InKeycap(double x, double y)
    {
        const double half = 7, radius = 3.5;
        double dx = Math.Max(0, Math.Abs(x - 8) - (half - radius));
        double dy = Math.Max(0, Math.Abs(y - 8) - (half - radius));
        return dx * dx + dy * dy <= radius * radius;
    }

    static bool InSymbol(AppIconState state, double x, double y) => state switch
    {
        AppIconState.Paused => OnStroke(x, y, 6, 5.2, 6, 10.8) || OnStroke(x, y, 10, 5.2, 10, 10.8),
        AppIconState.Warning => OnStroke(x, y, 8, 4.4, 8, 8.6) || OnStroke(x, y, 8, 11.5, 8, 11.5),
        _ => OnStroke(x, y, 5.6, 4.5, 5.6, 11.5) || OnStroke(x, y, 10.6, 4.5, 6, 8.6) || OnStroke(x, y, 7.4, 7.6, 10.8, 11.5),
    };

    /// <summary>点是否落在 1.8pt 宽的圆头线段上。</summary>
    static bool OnStroke(double x, double y, double x1, double y1, double x2, double y2)
    {
        double vx = x2 - x1, vy = y2 - y1, length = vx * vx + vy * vy;
        double t = length == 0 ? 0 : Math.Clamp(((x - x1) * vx + (y - y1) * vy) / length, 0, 1);
        double dx = x - x1 - t * vx, dy = y - y1 - t * vy;
        return dx * dx + dy * dy <= 0.9 * 0.9;
    }

    static (uint Tile, uint Hi, uint Lo, uint Badge) Palette(AppIconState state) => state switch
    {
        AppIconState.Paused => (0x6fb7a5, 0xbfe3d0, 0x3d8078, 0xf2c14e),
        AppIconState.Warning => (0xf2c14e, 0xffe6a3, 0xc98a3a, 0xe86a5a),
        _ => (0xe86a5a, 0xffb08a, 0xb23a48, 0x94b86a),
    };
}
