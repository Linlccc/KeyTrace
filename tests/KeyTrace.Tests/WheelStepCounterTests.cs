using KeyTrace.Services;
using SharpHook.Data;
using Xunit;

namespace KeyTrace.Tests;

public sealed class WheelStepCounterTests
{
    [Fact]
    public void Add_AccumulatesPartialStepsUntilWhole()
    {
        WheelStepCounter counter = new();
        Assert.Equal(0, counter.Add(1.0 / 3));
        Assert.Equal(0, counter.Add(1.0 / 3));
        Assert.Equal(1, counter.Add(1.0 / 3));
        Assert.Equal(2, counter.Add(2.5));
        Assert.Equal(1, counter.Add(0.5));
    }

    [Fact]
    public void Add_DirectionChangeDropsRemainder()
    {
        WheelStepCounter counter = new();
        Assert.Equal(0, counter.Add(0.9));
        Assert.Equal(0, counter.Add(-0.5));
        Assert.Equal(-1, counter.Add(-0.5));
        Assert.Equal(0, counter.Add(0));
        counter.Add(-0.9);
        counter.Reset();
        Assert.Equal(0, counter.Add(-0.9));
    }

    [Theory]
    [InlineData(360, 120, 3, 1)]
    [InlineData(-720, 120, 3, -2)]
    [InlineData(120, 120, 1, 1)]
    [InlineData(360, 0, 3, 0)]
    public void DetentSteps_NormalizesSystemScrollAmount(int rotation, int delta, int multiplier, double expected)
        => Assert.Equal(expected, WheelStepCounter.DetentSteps(rotation, delta, multiplier), 6);

    [Theory]
    [InlineData(MouseWheelScrollType.UnitScroll, 45, 10, 1)]
    [InlineData(MouseWheelScrollType.UnitScroll, -900, 10, -1)]
    [InlineData(MouseWheelScrollType.BlockScroll, 150, 10, 0.5)]
    [InlineData(MouseWheelScrollType.BlockScroll, 150, 0, 0)]
    public void MacSteps_CountsNotchesAndConvertsTrackpadPoints(MouseWheelScrollType type, int rotation, int delta, double expected)
        => Assert.Equal(expected, WheelStepCounter.MacSteps(type, rotation, delta), 6);
}
