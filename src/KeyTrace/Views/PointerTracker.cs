using AwAUI.Platform;
using AwAUI.UI;
using KeyTrace.Services;

namespace KeyTrace.Views;

/// <summary>跟踪全局指针与显示器布局并换算为界面坐标（实时页与鼠标页共用）。窗口隐藏到托盘时停止轮询。</summary>
public sealed class PointerTracker(double maxWidth, double maxHeight) : IDisposable
{
    const int PollMs = 33;

    readonly State<(bool Known, int X, int Y)> _pointer = new((false, 0, 0));
    readonly State<int> _layoutRev = new(0);
    (int Rev, bool Known, int X, int Y) _cacheKey;
    ScreenMap.Layout? _cached;
    Screens? _screens;
    Timer? _timer;
    int _posted;

    public void Start()
    {
        if (_timer is not null) return;
        _screens = AppServices.Screens;
        if (_screens is not null) _screens.Changed += OnScreensChanged;
        AppServices.UiActiveChanged += OnUiActiveChanged;
        Sync();
        _timer = new Timer(_ => Poll());
        OnUiActiveChanged();
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
        AppServices.UiActiveChanged -= OnUiActiveChanged;
        if (_screens is not null) _screens.Changed -= OnScreensChanged;
        _screens = null;
    }

    /// <summary>当前布局；显示器信息不可用时为 null。在渲染期间读取会自动建立依赖。</summary>
    public ScreenMap.Layout? Map
    {
        get
        {
            (bool known, int x, int y) = _pointer.Value;
            (int, bool, int, int) key = (_layoutRev.Value, known, x, y);
            if (_cached is null || key != _cacheKey)
            {
                // Windows / Linux 的指针原始坐标为物理像素，macOS（CGEvent）为全局点
                _cached = ScreenMap.Build(CurrentScreens(), rawIsPhysical: !OperatingSystem.IsMacOS(), known, x, y, maxWidth, maxHeight);
                _cacheKey = key;
            }
            return _cached;
        }
    }

    /// <summary>尚未收到指针位置时的说明。</summary>
    public static string IdleHint => AppServices.Live.Status switch
    {
        RecordingStatus.NoPermission => "缺少系统权限，无法读取指针位置",
        RecordingStatus.Error => "全局输入监听异常，无法读取指针位置",
        RecordingStatus.Starting => "正在启动全局输入监听，稍后显示",
        _ => "移动鼠标后显示指针位置",
    };

    void Poll()
    {
        // 上一次封送尚未执行时不再排队，避免界面线程繁忙时积压
        if (Interlocked.Exchange(ref _posted, 1) != 0) return;
        AppServices.Post(() =>
        {
            Volatile.Write(ref _posted, 0);
            if (_timer is not null) Sync();
        });
    }

    void Sync()
    {
        bool known = AppServices.Live.TryGetPointer(out int x, out int y);
        (bool, int, int) next = (known, x, y);
        if (next != _pointer.Peek()) _pointer.Value = next;
    }

    void OnUiActiveChanged()
        => _timer?.Change(AppServices.IsUiActive ? 0 : Timeout.Infinite, AppServices.IsUiActive ? PollMs : Timeout.Infinite);

    void OnScreensChanged() => AppServices.Post(() => _layoutRev.Value++);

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
}
