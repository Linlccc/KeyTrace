using System.Globalization;
using AwAUI.Platform;

namespace KeyTrace.Views;

/// <summary>显示器布局映射：把 AwAUI 枚举到的显示器按实际相对位置等比缩放到画布，并把全局指针坐标换算为所在屏幕与屏内位置。</summary>
internal static class ScreenMap
{
    public const double MaxCanvasWidth = 520;
    public const double MaxCanvasHeight = 224;

    /// <summary>画布上的一个显示器方块（坐标与尺寸单位为画布像素）。</summary>
    public sealed record Cell(
        string Id, string Label, string Resolution, bool IsPrimary,
        double X, double Y, double Width, double Height, double Scale);

    public sealed record Layout(
        double CanvasWidth, double CanvasHeight,
        IReadOnlyList<Cell> Cells,
        bool HasPointer, int ActiveIndex,
        double GlobalX, double GlobalY,
        double LocalX, double LocalY,
        double RatioX, double RatioY,
        double PointerX, double PointerY,
        string Region, string Summary)
    {
        public bool OnScreen => ActiveIndex >= 0 && ActiveIndex < Cells.Count;

        public Cell? Active => OnScreen ? Cells[ActiveIndex] : null;
    }

    /// <param name="screens">AwAUI 枚举到的显示器（逻辑像素 Bounds）。</param>
    /// <param name="rawIsPhysical">指针原始坐标是否为物理像素（Windows / Linux）而非逻辑点（macOS）。</param>
    public static Layout? Build(IReadOnlyList<Screen>? screens, bool rawIsPhysical, bool hasPointer, int rawX, int rawY, double maxWidth = MaxCanvasWidth, double maxHeight = MaxCanvasHeight)
    {
        if (screens is null || screens.Count == 0) return null;
        double limitW = maxWidth > 0 ? maxWidth : MaxCanvasWidth;
        double limitH = maxHeight > 0 ? maxHeight : MaxCanvasHeight;
        List<Screen> ordered = [];
        foreach (Screen screen in screens)
        {
            if (screen is not null && screen.Bounds.Width > 0 && screen.Bounds.Height > 0) ordered.Add(screen);
        }
        if (ordered.Count == 0) return null;

        // 按屏幕在虚拟桌面中的位置从左到右、从上到下编号
        ordered.Sort(static (a, b) =>
        {
            int cmp = a.Bounds.X.CompareTo(b.Bounds.X);
            if (cmp != 0) return cmp;
            cmp = a.Bounds.Y.CompareTo(b.Bounds.Y);
            if (cmp != 0) return cmp;
            cmp = b.IsPrimary.CompareTo(a.IsPrimary);
            if (cmp != 0) return cmp;
            return string.CompareOrdinal(a.Name, b.Name);
        });

        float minX = ordered[0].Bounds.X, minY = ordered[0].Bounds.Y;
        float maxX = ordered[0].Bounds.Right, maxY = ordered[0].Bounds.Bottom;
        foreach (Screen screen in ordered)
        {
            minX = MathF.Min(minX, screen.Bounds.X);
            minY = MathF.Min(minY, screen.Bounds.Y);
            maxX = MathF.Max(maxX, screen.Bounds.Right);
            maxY = MathF.Max(maxY, screen.Bounds.Bottom);
        }
        double unionW = Math.Max(1, maxX - minX);
        double unionH = Math.Max(1, maxY - minY);
        double scale = Math.Min(limitW / unionW, limitH / unionH);

        int active = -1;
        double rawScale = 1;
        if (hasPointer)
        {
            for (int i = 0; i < ordered.Count; i++)
            {
                Screen screen = ordered[i];
                // 物理像素坐标下，屏幕矩形 = 逻辑 Bounds × 各自缩放倍率
                double factor = rawIsPhysical ? PositiveScale(screen) : 1;
                double left = screen.Bounds.X * factor;
                double top = screen.Bounds.Y * factor;
                double right = screen.Bounds.Right * factor;
                double bottom = screen.Bounds.Bottom * factor;
                // 半开区间的整数安全写法：物理坐标由逻辑矩形乘缩放反推，存在极小浮点误差
                if (rawX >= left - 0.5 && rawX < right - 0.5 && rawY >= top - 0.5 && rawY < bottom - 0.5)
                {
                    active = i;
                    rawScale = factor;
                    break;
                }
            }
        }

        Cell[] cells = new Cell[ordered.Count];
        for (int i = 0; i < ordered.Count; i++)
        {
            Screen screen = ordered[i];
            cells[i] = new Cell(
                Id: "screen-" + i.ToString(CultureInfo.InvariantCulture),
                Label: "显示器 " + (i + 1).ToString(CultureInfo.InvariantCulture),
                Resolution: ResolutionText(screen),
                IsPrimary: screen.IsPrimary,
                X: Round((screen.Bounds.X - minX) * scale),
                Y: Round((screen.Bounds.Y - minY) * scale),
                Width: Round(screen.Bounds.Width * scale),
                Height: Round(screen.Bounds.Height * scale),
                Scale: screen.Scaling);
        }

        double canvasW = Round(unionW * scale);
        double canvasH = Round(unionH * scale);
        string summary = SummaryText(cells);

        if (active < 0)
            return new Layout(canvasW, canvasH, cells, hasPointer, -1, 0, 0, 0, 0, 0, 0, 0, 0, "", summary);

        Screen target = ordered[active];
        Cell cell = cells[active];
        double logicalX = rawX / rawScale;
        double logicalY = rawY / rawScale;
        double localX = logicalX - target.Bounds.X;
        double localY = logicalY - target.Bounds.Y;
        double ratioX = Math.Clamp(localX / target.Bounds.Width, 0, 1);
        double ratioY = Math.Clamp(localY / target.Bounds.Height, 0, 1);
        double pointerX = cell.X + ratioX * cell.Width;
        double pointerY = cell.Y + ratioY * cell.Height;
        return new Layout(
            canvasW, canvasH, cells, hasPointer, active,
            logicalX, logicalY, localX, localY, ratioX, ratioY, pointerX, pointerY,
            RegionOf(ratioX, ratioY), summary);
    }

    static double PositiveScale(Screen screen) => screen.Scaling > 0 ? screen.Scaling : 1;

    static double Round(double value) => Math.Round(value, 2);

    static string ResolutionText(Screen screen)
    {
        double factor = PositiveScale(screen);
        int width = (int)Math.Round(screen.Bounds.Width * factor);
        int height = (int)Math.Round(screen.Bounds.Height * factor);
        return width.ToString(CultureInfo.InvariantCulture) + " × " + height.ToString(CultureInfo.InvariantCulture);
    }

    static string SummaryText(Cell[] cells)
    {
        string text = "共 " + cells.Length.ToString(CultureInfo.InvariantCulture) + " 块显示器";
        foreach (Cell cell in cells)
        {
            if (cell.IsPrimary) return text + " · 主屏 " + cell.Resolution;
        }
        return text;
    }

    /// <summary>按屏内相对位置把屏幕划成九宫格，返回所在区域名称。</summary>
    static string RegionOf(double ratioX, double ratioY)
    {
        int column = ratioX < 1.0 / 3 ? 0 : ratioX < 2.0 / 3 ? 1 : 2;
        int row = ratioY < 1.0 / 3 ? 0 : ratioY < 2.0 / 3 ? 1 : 2;
        return (row, column) switch
        {
            (0, 0) => "左上方",
            (0, 1) => "正上方",
            (0, 2) => "右上方",
            (1, 0) => "左侧",
            (1, 1) => "正中心",
            (1, 2) => "右侧",
            (2, 0) => "左下方",
            (2, 1) => "正下方",
            _ => "右下方",
        };
    }
}
