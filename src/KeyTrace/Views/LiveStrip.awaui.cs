using AwAUI.UI;
using KeyTrace.Services;

namespace KeyTrace.Views;

public partial class LiveStrip
{
    readonly State<TodayCounters> _counters = new(AppServices.Live.Snapshot());
    readonly State<DateTime> _now = new(DateTime.Now);
    readonly State<int> _rev = new(0);

    protected override void OnMount()
    {
        base.OnMount();
        AppServices.Tick += OnTick;
        AppServices.Live.StatusChanged += OnStatusChanged;
        OnTick();
    }

    protected override void OnUnmount()
    {
        AppServices.Tick -= OnTick;
        AppServices.Live.StatusChanged -= OnStatusChanged;
        base.OnUnmount();
    }

    void OnTick()
    {
        _now.Value = DateTime.Now;
        _counters.Value = AppServices.Live.Snapshot();
    }

    void OnStatusChanged() => _rev.Value++;

    RecordingStatus Status
    {
        get
        {
            _ = _rev.Value;
            return AppServices.Live.Status;
        }
    }

    double KeysValue => _counters.Value.Keys;

    double ClicksValue => _counters.Value.Clicks;

    double WheelValue => _counters.Value.WheelSteps;

    double MoveMetersValue => _counters.Value.DistancePx / Fmt.PixelsPerMeter;

    string KeysText => Fmt.Num((long)Math.Round(KeysValue));

    string ClicksText => Fmt.Num((long)Math.Round(ClicksValue));

    string WheelText => Fmt.Num((long)Math.Round(WheelValue));

    string MoveText => FormatMeters(MoveMetersValue);

    static string FormatMeters(double meters) => Fmt.DistanceText(meters * Fmt.PixelsPerMeter);

    string StatusText => Status switch
    {
        RecordingStatus.Running => "记录中",
        RecordingStatus.Paused => "已暂停",
        RecordingStatus.NoPermission => "缺少权限",
        RecordingStatus.Error => "记录异常",
        _ => "启动中",
    };

    string HeroClass() => Status switch
    {
        RecordingStatus.Paused => "kt-hero kt-hero-paused",
        RecordingStatus.Error or RecordingStatus.NoPermission => "kt-hero kt-hero-danger",
        _ => "kt-hero",
    };

    string HeroDotClass() => Status switch
    {
        RecordingStatus.Running => "kt-hero-dot",
        RecordingStatus.Paused => "kt-hero-dot kt-hero-dot-warn",
        RecordingStatus.Error or RecordingStatus.NoPermission => "kt-hero-dot kt-hero-dot-danger",
        _ => "kt-hero-dot kt-hero-dot-idle",
    };

    string StatusTagClass() => Status switch
    {
        RecordingStatus.Paused => "kt-hero-tag kt-hero-tag-warn",
        RecordingStatus.Error or RecordingStatus.NoPermission => "kt-hero-tag kt-hero-tag-danger",
        _ => "kt-hero-tag",
    };

    string SubText => Status switch
    {
        RecordingStatus.Running => "正在后台记录，每秒刷新今日累计",
        RecordingStatus.Paused => "记录已暂停，恢复后继续累计",
        RecordingStatus.NoPermission => AppServices.Live.StatusMessage ?? "需要在系统设置中授予辅助功能权限",
        RecordingStatus.Error => AppServices.Live.StatusMessage ?? "全局输入监听启动失败",
        _ => "正在初始化全局输入监听",
    };
}
