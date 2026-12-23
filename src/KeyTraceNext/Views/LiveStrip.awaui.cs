using AwAUI.UI;
using KeyTraceNext.Services;

namespace KeyTraceNext;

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

    string StatusText => Status switch
    {
        RecordingStatus.Running => "记录中",
        RecordingStatus.Paused => "已暂停",
        RecordingStatus.NoPermission => "缺少权限",
        RecordingStatus.Error => "记录异常",
        _ => "启动中",
    };

    string LiveChipClass()
    {
        string cls = "live-chip";
        if (Status == RecordingStatus.Paused) cls += " is-paused";
        else if (Status is RecordingStatus.Error or RecordingStatus.NoPermission) cls += " is-error";
        return cls;
    }

    string LiveDotClass()
    {
        string cls = "live-dot";
        if (Status == RecordingStatus.Paused) cls += " is-paused";
        else if (Status is RecordingStatus.Error or RecordingStatus.NoPermission) cls += " is-error";
        return cls;
    }

    string SubText => Status switch
    {
        RecordingStatus.Running => "正在后台记录，每秒刷新今日累计",
        RecordingStatus.Paused => "记录已暂停，恢复后继续累计",
        RecordingStatus.NoPermission => "需要在系统设置中授予辅助功能权限",
        RecordingStatus.Error => AppServices.Live.StatusMessage ?? "全局输入监听启动失败",
        _ => "正在初始化全局输入监听",
    };
}
