using System.Globalization;
using AwA.Arc;
using AwAUI.Platform;
using AwAUI.UI;
using KeyTrace.Services;

namespace KeyTrace.Views;

public partial class ScreenBoard
{
    const int PointerPollMs = 33;

    readonly State<(bool Known, int X, int Y)> _pointer = new((false, 0, 0));
    readonly State<int> _layoutRev = new(0);
    ScreenMap.Layout? _cached;
    int _cacheScreensRev = -1;
    bool _cacheKnown;
    int _cacheX;
    int _cacheY;
    bool _hasApplied;
    int _appliedX;
    int _appliedY;
    bool _mounted;
    Timer? _pointerTimer;
    Screens? _screens;

    protected override void OnMount()
    {
        base.OnMount();
        _mounted = true;
        _screens = AppServices.Screens;
        if (_screens is not null) _screens.Changed += OnScreensChanged;
        AppServices.Live.StatusChanged += OnStatusChanged;
        SyncPointer();
        _pointerTimer = new Timer(_ => AppServices.Post(SyncPointer), null, PointerPollMs, PointerPollMs);
    }

    protected override void OnUnmount()
    {
        _mounted = false;
        _pointerTimer?.Dispose();
        _pointerTimer = null;
        if (_screens is not null) _screens.Changed -= OnScreensChanged;
        _screens = null;
        AppServices.Live.StatusChanged -= OnStatusChanged;
        base.OnUnmount();
    }

    void OnScreensChanged() => AppServices.Post(InvalidateLayout);

    void OnStatusChanged() => AppServices.Post(InvalidateLayout);

    void InvalidateLayout()
    {
        if (!_mounted) return;
        _cacheScreensRev = -1;
        _layoutRev.Value++;
    }

    void SyncPointer()
    {
        if (!_mounted) return;
        bool known = AppServices.Live.TryGetPointer(out int x, out int y);
        if (known == _hasApplied && (!known || (x == _appliedX && y == _appliedY))) return;
        _hasApplied = known;
        _appliedX = x;
        _appliedY = y;
        _pointer.Value = (known, x, y);
    }

    ScreenMap.Layout? Map
    {
        get
        {
            (bool known, int x, int y) = _pointer.Value;
            int rev = _layoutRev.Value;
            if (_cached is null || rev != _cacheScreensRev || known != _cacheKnown || x != _cacheX || y != _cacheY)
            {
                // Windows / Linux 的指针原始坐标为物理像素，macOS（CGEvent）为全局点
                _cached = ScreenMap.Build(CurrentScreens(), rawIsPhysical: !OperatingSystem.IsMacOS(), known, x, y);
                _cacheScreensRev = rev;
                _cacheKnown = known;
                _cacheX = x;
                _cacheY = y;
            }
            return _cached;
        }
    }

    static IReadOnlyList<Screen>? CurrentScreens()
    {
        try
        {
            return AppServices.Screens?.All;
        }
        catch
        {
            return null;
        }
    }

    static string Px(double value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "px";

    static string CanvasStyle(ScreenMap.Layout map)
        => "width:" + Px(map.CanvasWidth) + ";height:" + Px(map.CanvasHeight);

    static string CellStyle(ScreenMap.Cell cell)
        => "left:" + Px(cell.X) + ";top:" + Px(cell.Y) + ";width:" + Px(cell.Width) + ";height:" + Px(cell.Height);

    static string CellClass(ScreenMap.Layout map, ScreenMap.Cell cell)
        => cell == map.Active ? "kt-screen is-active" : "kt-screen";

    static string CrossHStyle(ScreenMap.Cell cell, ScreenMap.Layout map)
        => "left:" + Px(cell.X) + ";top:" + Px(map.PointerY) + ";width:" + Px(cell.Width);

    static string CrossVStyle(ScreenMap.Cell cell, ScreenMap.Layout map)
        => "left:" + Px(map.PointerX) + ";top:" + Px(cell.Y) + ";height:" + Px(cell.Height);

    static string PointerStyle(ScreenMap.Layout map)
        => "left:" + Px(map.PointerX) + ";top:" + Px(map.PointerY);

    static string GlobalCoords(ScreenMap.Layout map)
        => Fmt.Num((long)Math.Round(map.GlobalX)) + " × " + Fmt.Num((long)Math.Round(map.GlobalY));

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

    string HeadIdleText(ScreenMap.Layout map)
        => map.HasPointer ? "指针不在显示器范围内" : "等待指针位置";

    string IdleTitle(ScreenMap.Layout map)
        => map.HasPointer ? "指针不在显示器范围内" : "等待指针位置";

    string IdleHint(ScreenMap.Layout map)
    {
        if (map.HasPointer) return "标记只会在指针进入某块显示器时出现";
        return AppServices.Live.Status switch
        {
            RecordingStatus.NoPermission => "缺少系统权限，无法读取全局指针位置",
            RecordingStatus.Error => "全局输入监听异常，暂时无法读取指针位置",
            RecordingStatus.Starting => "正在启动全局输入监听，稍后显示指针位置",
            _ => "移动鼠标后显示指针所在位置",
        };
    }

    static string IdleNote
        => "全局指针位置来自系统输入钩子；Wayland 等仅提供相对位移的会话无法取得绝对坐标，此处只展示显示器布局。";

    static string FooterHint(ScreenMap.Layout map)
        => map.OnScreen ? "指针坐标按逻辑像素计算" : map.HasPointer ? "指针不在显示器范围内" : "等待指针位置";
}
