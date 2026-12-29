using System.Globalization;
using AwAUI.UI;
using KeyTrace.Services;

namespace KeyTrace.Views;

public partial class ScreenBoard
{
    readonly PointerTracker _tracker = new(ScreenMap.MaxCanvasWidth, ScreenMap.MaxCanvasHeight);
    readonly State<int> _statusRev = new(0);

    protected override void OnMount()
    {
        base.OnMount();
        AppServices.Live.StatusChanged += OnStatusChanged;
        _tracker.Start();
    }

    protected override void OnUnmount()
    {
        _tracker.Dispose();
        AppServices.Live.StatusChanged -= OnStatusChanged;
        base.OnUnmount();
    }

    void OnStatusChanged() => _statusRev.Value++;

    ScreenMap.Layout? Map => _tracker.Map;

    static string GlobalCoords(ScreenMap.Layout map)
        => Fmt.Num((long)Math.Round(map.GlobalX)) + " · " + Fmt.Num((long)Math.Round(map.GlobalY));

    static string RatioText(ScreenMap.Layout map)
        => Percent(map.RatioX) + " · " + Percent(map.RatioY);

    static string Percent(double ratio)
        => ((int)Math.Round(ratio * 100)).ToString(CultureInfo.InvariantCulture) + "%";

    static string ActiveSubtitle(ScreenMap.Cell cell)
        => Math.Abs(cell.Scale - 1) > 0.001
            ? cell.Resolution + " · 缩放 " + Percent(cell.Scale)
            : cell.Resolution;

    static string ScreenCountText(ScreenMap.Layout map)
        => map.Cells.Count.ToString(CultureInfo.InvariantCulture) + " 块";

    static string IdleTitle(ScreenMap.Layout map)
        => map.HasPointer ? "指针不在显示器范围内" : "等待指针位置";

    string IdleHint(ScreenMap.Layout map)
    {
        _ = _statusRev.Value;
        return map.HasPointer ? "标记只会在指针进入某块显示器时出现" : PointerTracker.IdleHint;
    }

    static string FooterHint(ScreenMap.Layout map)
        => map.OnScreen ? "指针坐标按逻辑像素计算" : IdleTitle(map);
}
