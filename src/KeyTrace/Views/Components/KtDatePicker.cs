using System.Globalization;
using AwAUI.Platform;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;

namespace KeyTrace.Views.Components;

/// <summary>像素日期选择器：方形输入触发块 + 7 列方块日历弹层（无圆角、硬投影）。</summary>
public sealed class KtDatePicker : Component
{
    public DateOnly? Value { get; set; }

    public Action<DateOnly>? ValueChanged { get; set; }

    static readonly string[] s_weekdays = ["日", "一", "二", "三", "四", "五", "六"];

    readonly State<bool> _open = new(false);
    readonly State<int> _rev = new(0);
    int _viewYear;
    int _viewMonth;

    protected override Node Build()
    {
        _ = _rev.Value;
        DateOnly current = Value ?? DateOnly.FromDateTime(DateTime.Today);
        bool open = _open.Value;
        return new Div
        {
            Class = "kt-datepicker",
            OnKeyDown = e =>
            {
                if (!_open.Peek() || e.PhysicalKey != PhysicalKey.Escape) return;
                e.PreventDefault();
                _open.Value = false;
            },
            Children =
            [
                new Button
                {
                    Class = open ? "kt-date-trigger is-open" : "kt-date-trigger",
                    Children =
                    [
                        new Div { Class = "kt-date-trigger-icon", Children = [new Icon(AppIcons.Calendar) { Size = "16px" }] },
                        new Text(current.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) { Class = "kt-date-trigger-text" },
                        new Div { Class = "kt-date-trigger-mark" },
                    ],
                    OnClick = _ => Toggle(current),
                },
                // 透明遮罩：点击日历以外的任意位置即关闭
                open ? new Div { Class = "kt-date-backdrop", OnClick = _ => _open.Value = false } : null,
                open ? BuildPopup(current) : null,
            ],
        };
    }

    void Toggle(DateOnly current)
    {
        _viewYear = current.Year;
        _viewMonth = current.Month;
        _open.Value = !_open.Peek();
    }

    void ShiftMonth(int delta)
    {
        // 限制在 DateOnly 可表示的年份内，避免翻页越界
        int months = Math.Clamp(_viewYear * 12 + _viewMonth - 1 + delta, 12, 9999 * 12 + 11);
        _viewYear = months / 12;
        _viewMonth = months % 12 + 1;
        _rev.Value++;
    }

    Node BuildPopup(DateOnly current)
    {
        var grid = new Div { Class = "kt-cal-grid" };
        for (int i = (int)new DateOnly(_viewYear, _viewMonth, 1).DayOfWeek; i > 0; i--)
            grid.Children.Add(new Div { Class = "kt-cal-empty" });
        for (int day = 1; day <= DateTime.DaysInMonth(_viewYear, _viewMonth); day++)
        {
            var date = new DateOnly(_viewYear, _viewMonth, day);
            grid.Children.Add(new Button
            {
                Class = date == current ? "kt-cal-cell is-selected" : "kt-cal-cell",
                Children = [new Text(day.ToString(CultureInfo.InvariantCulture))],
                OnClick = _ =>
                {
                    _open.Value = false;
                    ValueChanged?.Invoke(date);
                },
            });
        }

        return new Div
        {
            Class = "kt-date-pop",
            Children =
            [
                new Div
                {
                    Class = "kt-cal-head",
                    Children =
                    [
                        MonthButton(AppIcons.ChevronLeft, "上个月", -1),
                        new Text($"{_viewYear} 年 {_viewMonth} 月") { Class = "kt-cal-title" },
                        MonthButton(AppIcons.ChevronRight, "下个月", 1),
                    ],
                },
                new Div { Class = "kt-cal-week", Children = [.. s_weekdays.Select(label => new Text(label))] },
                grid,
            ],
        };
    }

    Button MonthButton(SvgDocument icon, string label, int delta) => new()
    {
        Class = "kt-cal-nav",
        AriaLabel = label,
        Children = [new Icon(icon) { Size = "16px" }],
        OnClick = _ => ShiftMonth(delta),
    };

    protected override bool PropsEqual(Component other)
        => other is KtDatePicker o
            && Value == o.Value
            && Equals(ValueChanged, o.ValueChanged);

    protected override void AdoptProps(Component other)
    {
        var o = (KtDatePicker)other;
        Value = o.Value;
        ValueChanged = o.ValueChanged;
    }
}
