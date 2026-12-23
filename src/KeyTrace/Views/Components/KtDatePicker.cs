using System.Globalization;
using AwAUI.UI;
using KeyTrace.Native;

namespace KeyTrace.Views.Components;

/// <summary>像素日期选择器：方形输入触发块 + 7 列方块日历弹层（无圆角、硬投影）。</summary>
public sealed class KtDatePicker : Component
{
    public DateOnly? Value { get; set; }

    public Action<DateOnly>? ValueChanged { get; set; }

    readonly State<bool> _open = new(false);
    readonly State<int> _rev = new(0);
    int _viewYear;
    int _viewMonth;

    protected override Node Build()
    {
        _ = _rev.Value;
        DateOnly current = Value ?? DateOnly.FromDateTime(DateTime.Today);
        var wrap = new Div { Class = "kt-datepicker" };

        var trigger = new Div { Class = _open.Value ? "kt-date-trigger is-open" : "kt-date-trigger", TabIndex = 0 };
        trigger.Children.Add(new Div { Class = "kt-date-trigger-icon", Children = { new Icon(AppIcons.Calendar) { Size = "16px" } } });
        trigger.Children.Add(new Text(current.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) { Class = "kt-date-trigger-text" });
        trigger.Children.Add(new Div { Class = "kt-date-trigger-mark" });
        trigger.OnClick = _ => Toggle(current);
        wrap.Children.Add(trigger);

        if (_open.Value)
            wrap.Children.Add(BuildPopup(current));
        return wrap;
    }

    void Toggle(DateOnly current)
    {
        if (_open.Value)
        {
            _open.Value = false;
        }
        else
        {
            _viewYear = current.Year;
            _viewMonth = current.Month;
            _open.Value = true;
        }
        _rev.Value++;
    }

    void ShiftMonth(int delta)
    {
        int month = _viewMonth + delta;
        int year = _viewYear;
        if (month < 1) { month = 12; year--; }
        else if (month > 12) { month = 1; year++; }
        _viewYear = year;
        _viewMonth = month;
        _rev.Value++;
    }

    Node BuildPopup(DateOnly current)
    {
        var pop = new Div { Class = "kt-date-pop" };
        var head = new Div { Class = "kt-cal-head" };
        var prev = new Div { Class = "kt-cal-nav", TabIndex = 0, Children = { new Icon(AppIcons.ChevronLeft) { Size = "16px" } } };
        prev.OnClick = _ => ShiftMonth(-1);
        head.Children.Add(prev);
        head.Children.Add(new Text($"{_viewYear} 年 {_viewMonth} 月") { Class = "kt-cal-title" });
        var next = new Div { Class = "kt-cal-nav", TabIndex = 0, Children = { new Icon(AppIcons.ChevronRight) { Size = "16px" } } };
        next.OnClick = _ => ShiftMonth(1);
        head.Children.Add(next);
        pop.Children.Add(head);

        var week = new Div { Class = "kt-cal-week" };
        foreach (string label in new[] { "日", "一", "二", "三", "四", "五", "六" })
            week.Children.Add(new Text(label));
        pop.Children.Add(week);

        var grid = new Div { Class = "kt-cal-grid" };
        var first = new DateOnly(_viewYear, _viewMonth, 1);
        int offset = (int)first.DayOfWeek;
        for (int i = 0; i < offset; i++)
            grid.Children.Add(new Div { Class = "kt-cal-empty" });
        int days = DateTime.DaysInMonth(_viewYear, _viewMonth);
        for (int day = 1; day <= days; day++)
        {
            var date = new DateOnly(_viewYear, _viewMonth, day);
            bool selected = date == current;
            var cell = new Div { Class = selected ? "kt-cal-cell is-selected" : "kt-cal-cell", TabIndex = 0 };
            cell.Children.Add(new Text(day.ToString(CultureInfo.InvariantCulture)));
            DateOnly picked = date;
            cell.OnClick = _ =>
            {
                _open.Value = false;
                _rev.Value++;
                ValueChanged?.Invoke(picked);
            };
            grid.Children.Add(cell);
        }
        pop.Children.Add(grid);
        return pop;
    }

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
