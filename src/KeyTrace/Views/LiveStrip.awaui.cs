using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

/// <summary>总览页查看历史范围时，顶部保留的一行今日实时读数。</summary>
public partial class LiveStrip
{
    readonly State<TodayCounters> _counters = new(AppServices.Live.Snapshot());
    readonly State<int> _rev = new(0);

    protected override void OnMount()
    {
        base.OnMount();
        AppServices.Tick += OnTick;
        AppServices.Live.StatusChanged += OnStatusChanged;
    }

    protected override void OnUnmount()
    {
        AppServices.Tick -= OnTick;
        AppServices.Live.StatusChanged -= OnStatusChanged;
        base.OnUnmount();
    }

    void OnTick()
    {
        if (AppServices.IsUiActive) _counters.Value = AppServices.Live.Snapshot();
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

    IReadOnlyList<(SvgDocument Icon, string Label, string Value)> Items
    {
        get
        {
            TodayCounters today = _counters.Value;
            return
            [
                (AppIcons.Keyboard, "按键", Fmt.Num(today.Keys) + " 次"),
                (AppIcons.PointerClick, "点击", Fmt.Num(today.Clicks) + " 次"),
                (AppIcons.Mouse, "滚轮", Fmt.Num(today.WheelSteps) + " 格"),
                (AppIcons.Move, "移动", Fmt.DistanceText(today.DistancePx)),
            ];
        }
    }
}
