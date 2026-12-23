using System;
using KeyTraceNext.Models;
using Xunit;

namespace KeyTraceNext.Tests;

public sealed class RangeSelectionTests
{
    static readonly DateTime Now = new(2026, 12, 16, 15, 30, 0);

    [Fact]
    public void Today_CoversWholeCurrentDay()
    {
        RangeSelection range = RangeSelection.Create(RangeKind.Today, Now);
        Assert.Equal(new DateTime(2026, 12, 16), range.StartLocal);
        Assert.Equal(new DateTime(2026, 12, 17), range.EndLocalExclusive);
        Assert.Equal(1, range.Days);
        Assert.True(range.IsSingleDay);
        Assert.Equal("今天", range.Label);
        Assert.Equal(RangeKind.Today, range.Kind);
    }

    [Fact]
    public void Yesterday_EndsAtStartOfToday()
    {
        RangeSelection range = RangeSelection.Create(RangeKind.Yesterday, Now);
        Assert.Equal(new DateTime(2026, 12, 15), range.StartLocal);
        Assert.Equal(new DateTime(2026, 12, 16), range.EndLocalExclusive);
        Assert.Equal(1, range.Days);
        Assert.Equal("昨天", range.Label);
    }

    [Theory]
    [InlineData(RangeKind.Last7Days, 7, 12, 10, "近 7 天")]
    [InlineData(RangeKind.Last30Days, 30, 11, 17, "近 30 天")]
    public void RollingRanges_IncludeToday(RangeKind kind, int expectedDays, int startMonth, int startDay, string label)
    {
        RangeSelection range = RangeSelection.Create(kind, Now);
        Assert.Equal(new DateTime(2026, startMonth, startDay), range.StartLocal);
        Assert.Equal(new DateTime(2026, 12, 17), range.EndLocalExclusive);
        Assert.Equal(expectedDays, range.Days);
        Assert.Equal(label, range.Label);
    }

    [Fact]
    public void ThisMonth_CoversCalendarMonth()
    {
        RangeSelection range = RangeSelection.Create(RangeKind.ThisMonth, Now);
        Assert.Equal(new DateTime(2026, 12, 1), range.StartLocal);
        Assert.Equal(new DateTime(2027, 1, 1), range.EndLocalExclusive);
        Assert.Equal(31, range.Days);
        Assert.Equal("本月", range.Label);
    }

    [Fact]
    public void CustomRange_NormalizesReversedDates()
    {
        RangeSelection range = RangeSelection.Create(RangeKind.Custom, Now, new DateTime(2026, 12, 10, 8, 0, 0), new DateTime(2026, 12, 1, 23, 0, 0));
        Assert.Equal(new DateTime(2026, 12, 1), range.StartLocal);
        Assert.Equal(new DateTime(2026, 12, 11), range.EndLocalExclusive);
        Assert.Equal(10, range.Days);
        Assert.Equal(RangeKind.Custom, range.Kind);
        Assert.False(string.IsNullOrWhiteSpace(range.Label));
    }

    [Fact]
    public void CustomRange_SingleDay_IsSingleDay()
    {
        RangeSelection range = RangeSelection.Create(RangeKind.Custom, Now, new DateTime(2026, 12, 5), new DateTime(2026, 12, 5));
        Assert.Equal(new DateTime(2026, 12, 5), range.StartLocal);
        Assert.Equal(new DateTime(2026, 12, 6), range.EndLocalExclusive);
        Assert.True(range.IsSingleDay);
    }

    [Theory]
    [InlineData(RangeKind.Today, "今天")]
    [InlineData(RangeKind.Yesterday, "昨天")]
    [InlineData(RangeKind.Last7Days, "近 7 天")]
    [InlineData(RangeKind.Last30Days, "近 30 天")]
    [InlineData(RangeKind.ThisMonth, "本月")]
    [InlineData(RangeKind.Custom, "自定义")]
    public void KindLabel_ReturnsChineseLabel(RangeKind kind, string expected) => Assert.Equal(expected, RangeSelection.KindLabel(kind));

    [Fact]
    public void Controller_Refresh_OnlyRaisesWhenRangeChanges()
    {
        RangeController controller = new();
        int changed = 0;
        controller.Changed += () => changed++;

        DateTime now = DateTime.Now;
        Assert.False(controller.Refresh(now));
        Assert.Equal(0, changed);

        bool advanced = controller.Refresh(now.AddDays(2));
        Assert.True(advanced);
        Assert.Equal(1, changed);
        Assert.Equal(now.Date.AddDays(2), controller.Current.StartLocal);
    }

    [Fact]
    public void Controller_SelectCustom_SwapsDatesAndRaises()
    {
        RangeController controller = new();
        int changed = 0;
        controller.Changed += () => changed++;
        controller.SelectCustom(new DateTime(2026, 3, 20), new DateTime(2026, 3, 10));

        Assert.Equal(1, changed);
        Assert.Equal(RangeKind.Custom, controller.SelectedKind);
        Assert.Equal(new DateTime(2026, 3, 10), controller.CustomStart);
        Assert.Equal(new DateTime(2026, 3, 20), controller.CustomEnd);
        Assert.Equal(new DateTime(2026, 3, 10), controller.Current.StartLocal);
        Assert.Equal(new DateTime(2026, 3, 21), controller.Current.EndLocalExclusive);
    }
}
